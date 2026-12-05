using KdamChatuna.Data;
using KdamChatuna.Data.Seed;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace KdamChatuna.Tests;

/// <summary>
/// בדיקות אינטגרטיביות ל-GET /api/reminders/upcoming מול ה-API האמיתי (WebApplicationFactory).
/// ה-DbContext מוחלף ב-SQLite בזיכרון כדי שלא יהיה תלות ב-PostgreSQL.
/// מאמתות את הבאג שתוקן: תזכורות שעברו לא יוחזרו כ"קרובות".
/// </summary>
public class RemindersApiTests : IClassFixture<RemindersApiFactory>
{
    private readonly HttpClient _client;
    private readonly RemindersApiFactory _factory;

    public RemindersApiTests(RemindersApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Upcoming_ExcludesPastReminders()
    {
        await AuthenticateAsBrideAsync();

        // התזכורת היחידה ב-seed היא עתידית; כדי לבדוק את הבאג צריך תזכורת *בעבר* קיימת.
        // POST /api/reminders דוחה עבר, לכן מזריקים ישירות למסד דרך ה-factory.
        var pastId = await _factory.InsertReminderAsync(
            remindAtUtc: DateTime.UtcNow.AddDays(-1), message: "תזכורת שנשכחה בעבר");

        var response = await _client.GetAsync("/api/reminders/upcoming");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var items = await ReadArrayAsync(response);
        Assert.DoesNotContain(items, r => r.GetProperty("id").GetInt32() == pastId);

        var now = DateTime.UtcNow;
        foreach (var r in items)
        {
            var remindAt = r.GetProperty("remindAtUtc").GetDateTime().ToUniversalTime();
            Assert.True(remindAt >= now.AddMinutes(-1),
                $"תזכורת {r.GetProperty("id")} בעבר הוחזרה: {remindAt:o} < now {now:o}");
        }
    }

    [Fact]
    public async Task Upcoming_ReturnsFutureReminder_AfterItIsCreated()
    {
        await AuthenticateAsBrideAsync();

        var future = DateTime.UtcNow.AddDays(2);
        var create = await _client.PostAsJsonAsync("/api/reminders",
            new { message = "בדיקת אימות", remindAtUtc = future });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await ReadObjectAsync(create);
        var createdId = created.GetProperty("id").GetInt32();

        var response = await _client.GetAsync("/api/reminders/upcoming");
        var items = await ReadArrayAsync(response);
        Assert.Contains(items, r => r.GetProperty("id").GetInt32() == createdId);
    }

    [Fact]
    public async Task Create_PastReminder_BadRequest()
    {
        await AuthenticateAsBrideAsync();

        var past = DateTime.UtcNow.AddDays(-1);
        var response = await _client.PostAsJsonAsync("/api/reminders",
            new { message = "בעבר", remindAtUtc = past });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- עזר ----

    private async Task AuthenticateAsBrideAsync()
    {
        var login = await _client.PostAsJsonAsync("/api/auth/login",
            new { email = DbSeeder.DemoBrideEmail, password = DbSeeder.DemoPassword });

        if (login.StatusCode != HttpStatusCode.OK)
        {
            var raw = await login.Content.ReadAsStringAsync();
            Assert.Fail($"Login failed {login.StatusCode}: {raw}");
        }
        var body = await ReadObjectAsync(login);
        var token = body.GetProperty("token").GetString();
        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
    }

    private static async Task<JsonElement> ReadObjectAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private static async Task<List<JsonElement>> ReadArrayAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.EnumerateArray().Select(e => e.Clone()).ToList();
    }
}

/// <summary>
/// מפעילה את ה-API האמיתי (Program) עם DbContext על SQLite בזיכרון,
/// כשזמן קריאה של בדיקה אחרת לא דולף. Seed של פיתוח מופעל כדי שיהיה הנתונים הנדרשים.
/// </summary>
public sealed class RemindersApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection;

    public RemindersApiFactory()
    {
        // חיבור SQLite בזיכרון חי כל עוד החיבור פתוח.ומרבים אותו בפתיחה.
        _connection = new SqliteConnection("DataSource=:memory:;Mode=Memory;Cache=Shared");
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" (לא "Development") — כדי שה-Seed של ה-API לא ינסהיג ל-PostgreSQL.
        builder.UseEnvironment("Testing");
        // רושמים את הלוג של ASP.NET Core ל-Console כדי לראות חריגות בבדיקות.
        builder.ConfigureLogging(l => l.ClearProviders().AddConsole().SetMinimumLevel(LogLevel.Debug));

        // Jwt:Key נקרא ב-Program.cs *לפני* Build. לכן חייבים להזין אותו ב-Host configuration,
        // ולא ב-App configuration (שנקראת רק אחרי ש-Program כבר קרא את הערך).
        builder.UseSetting("Jwt:Key", "TestingKey_At_Least_32_Characters_Long!");
        builder.UseSetting("Jwt:Issuer", "KdamChatuna");
        builder.UseSetting("Jwt:Audience", "KdamChatunaClient");
        builder.UseSetting("Jwt:ExpiryMinutes", "240");
        // אותה סיבה ל-ConnectionString: GetConnectionString נקרא ב-Program.
        builder.UseSetting("ConnectionStrings:Default", "Host=placeholder;Database=placeholder");

        builder.ConfigureServices(services =>
        {
            // הסרת ה-DbContext של PostgreSQL (ירש את החיבור מהתצורה) והחלפה ב-SQLite.
            services.RemoveAll(typeof(DbContextOptions<AppDbContext>));

            services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));
        });
    }

    // ה-API לא מריץ EnsureCreated ב-"Testing" (רק Swagger/Seed ב-Development).
    // הבדיקה האחרונה לא יכולה להסתמך על זה, לכן יוצרים את הסכימה וזורעים מראש.
    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.EnsureCreated();
        DbSeeder.SeedAsync(db).GetAwaiter().GetResult();
        return host;
    }

    /// <summary>
    /// מזריקה תזכורת ישירות למסד (עוקף את הוולידציה של ה-API) — כדי שהבדיקה
    /// תוכל לבדוק תזכורת *בעבר*, שה-POST דוחה. מחזירה את ה-Id שנוצר.
    /// </summary>
    public async Task<int> InsertReminderAsync(DateTime remindAtUtc, string message)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var bride = await db.Members.FirstAsync(m => m.Email == DbSeeder.DemoBrideEmail);
        var reminder = new KdamChatuna.Core.Entities.Reminder
        {
            BrideId = bride.Id,
            Message = message,
            RemindAtUtc = DateTime.SpecifyKind(remindAtUtc, DateTimeKind.Utc),
            IsActive = true
        };
        db.Reminders.Add(reminder);
        await db.SaveChangesAsync();
        return reminder.Id;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }
}
