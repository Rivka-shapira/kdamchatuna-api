using AutoMapper;
using KdamChatuna.API.Middleware;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Repositories;
using KdamChatuna.Core.Interfaces.Services;
using KdamChatuna.Data;
using KdamChatuna.Data.Repositories;
using KdamChatuna.Service.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using NLog.Web;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Render (ורוב ה-PaaS) מספקים את הפורט ב-$PORT ומצפים שה-app יקשיב עליו.
// ASP.NET Core קורא ASPNETCORE_URLS; אם רק PORT מוגדר — מתרגמים.
// בפיתוח אין PORT — לא נוגעים; launchSettings עדיין קובע.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port) && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

// NLog — מחליף את ה-built-in logger. הקוד ממשיך להשתמש ב-ILogger.
builder.Logging.ClearProviders();
builder.Host.UseNLog();

builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        // snake/Pascal → camelCase, כדי שהלקוח יקבל items/totalPages/remindAtUtc
        o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        // enums כשמות — "Bride" ולא 1 — קריא יותר ל-API ציבורי
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });
// CORS: בפיתוח — הקליינט המקומי. בענן — הדומיין של GitHub Pages (והדומיין Render אם יש).
// רשימת ה-origins מגיעה מ-JSON:AllowedOrigins (מערך) — ערכים מופרדים בפסיק
// ב-Microsoft.AspNetCore integration של Render (comma-separated string).
// ברירת מחדל: localhost — כדי שהעבודה המקומית לא תישבר.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:8080" };
builder.Services.AddCors(o => o.AddPolicy("Client", p =>
{
    // "*" = פתוח לכל (קל לפיתוח אך לא מומלץ לפרודקשן). שאר המקרים — רשימה מדויקת.
    if (allowedOrigins.Any(o => o == "*"))
    {
        p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
    }
    else
    {
        p.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
    }
}));
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "KdamChatuna API", Version = "v1" });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "הזיני: Bearer {token}",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// --- בדיקת קונפיגורציה מוקדמת ---
// בענן (Production) אין user-secrets — הערכים חייבים לבוא ממשתני סביבה
// (ConnectionStrings__Default, Jwt__Key...). אם חסר ערך קריטי, נכשול כאן עם
// הודעה ברורה, ולא עם "Host can't be null" עמוק בתוך EF.
var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "חסר ConnectionStrings:Default. " +
        "בפיתוח: dotnet user-secrets set \"ConnectionStrings:Default\" \"...\". " +
        "בענן: הגדירו משתנה סביבה ConnectionStrings__Default.");
}

var jwtKeyEarly = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKeyEarly) || jwtKeyEarly.Length < 32)
{
    throw new InvalidOperationException(
        "חסר Jwt:Key או שהוא קצר מ-32 תווים. " +
        "בפיתוח: dotnet user-secrets set \"Jwt:Key\" \"<מפתח ארוך>\". " +
        "בענן: הגדירו משתנה סביבה Jwt__Key.");
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<ITaskRepository, TaskRepository>();
builder.Services.AddScoped<ISlotRepository, SlotRepository>();
builder.Services.AddScoped<IVendorRepository, VendorRepository>();

// AutoMapper 15 דורש ILoggerFactory לבנאי MapperConfiguration (שונה מ-13).
// IMapper חסר מצב — Singleton. המפתח: sp של ה-factory, לא BuildServiceProvider.
builder.Services.AddSingleton<IMapper>(sp =>
{
    var loggerFactory = sp.GetRequiredService<ILoggerFactory>();
    var cfg = new MapperConfiguration(
        c => c.AddProfile<KdamChatuna.Service.Mapping.MappingProfile>(),
        loggerFactory);
    cfg.AssertConfigurationIsValid();
    return cfg.CreateMapper();
});
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IWeddingService, WeddingService>();
builder.Services.AddScoped<IAvailabilityService, AvailabilityService>();
builder.Services.AddScoped<ISlotService, SlotService>();
builder.Services.AddScoped<IVendorService, VendorService>();

// jwtKeyEarly אומת למעלה (לא ריק, ≥32 תווים) — בטוח להשתמש בו כאן.
var jwtKey = jwtKeyEarly;

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    // זריעת נתוני דמו — מבוטלת. המסד נפתח ריק, וכל משתמשת נרשמת בעצמה.
    // להפעלה מחדש (למשל לבדיקות): SEED_DEMO=true
    if (string.Equals(
            app.Configuration["SEED_DEMO"], "true", StringComparison.OrdinalIgnoreCase))
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await KdamChatuna.Data.Seed.DbSeeder.SeedAsync(db);
        app.Logger.LogInformation("Demo seed executed (SEED_DEMO=true).");
    }
}
else
{
    // Production/Staging: "dotnet ef database update" מתבצע אוטומטית בעלייה.
    // בענן (Neon) אין מסד מקומי "מוכן" — ה-migrations חייבות ליצור את הסכימה.
    // זו הדרך הסטנדרטית ל-Render: ה-container עולה, מיגרציה רצה, ואז מתחילים.
    // מבטיחים שהסכימה תהיה זהה לקוד — לא לתלות בסקריפט חיצוני.
    try
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
        app.Logger.LogInformation("Database migrations applied (Production).");
    }
    catch (Exception ex)
    {
        // אם ה-migration נכשל — לא ממשיכים. שרת בלי סכימה הוא חסר תועלת.
        app.Logger.LogCritical(ex, "Database migration failed — aborting startup.");
        throw;
    }
}

// סדר ה-pipeline (דרישת סעיף 10):
// 1. CorrelationId ראשון — כל לוג בהמשך יישא את המזהה, גם אם ErrorHandling נתפס
// 2. ErrorHandling עוטף את הכל — חריגה מכל נקודה נהפכת ל-JSON אחיד
// 3. CORS 4. Authentication 5. Authorization
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ErrorHandlingMiddleware>();

// HTTPS redirect: מקומית — נדרש. בענן (Render/PaaS) ה-proxy מסיים TLS ומעביר
// HTTP פנימי ל-container; ה-redirect היה גורם ללופ אינסופי. מדלגים בפרודקשן.
// (Render מספק X-Forwarded-Proto; דפוס מקובל: ForwardedHeaders).
if (app.Environment.IsDevelopment())
    app.UseHttpsRedirection();
app.UseCors("Client");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

// נדרש ל-WebApplicationFactory<Program> בפרויקט הבדיקות.
// minimal-hosting מסתיר את Program כברירת מחדל; זה הופך אותה לנגישה.
public partial class Program { }