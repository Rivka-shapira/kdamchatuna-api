using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using Microsoft.EntityFrameworkCore;
using TaskStatus = KdamChatuna.Core.Enums.TaskStatus;

namespace KdamChatuna.Data.Seed;

/// <summary>
/// נתוני דמו למערכת. אידמפוטנטי: אם כבר קיימים Members — מדלג ואינו נוגע בנתונים.
/// כל הסיסמאות הן אותה סיסמת דמו, מוצפנות ב-PBKDF2 בפורמט של AuthService (salt.hash).
///
/// מיועד להרצה בסביבת Development בלבד (ראו Program.cs). בענן המסד נשאר ריק,
/// ובעלות המקצוע האמיתיות יירשמו וייצרו סלוטים דרך ה-API.
/// </summary>
public static class DbSeeder
{
    public const string DemoPassword = "Bride123!";

    public const string DemoBrideEmail = "sara@demo.com";
    public const string DemoVendorEmail = "vendor@demo.com";
    public const string DemoAdminEmail = "admin@demo.com";

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (await db.Members.AnyAsync(ct))
            return;

        var passwordHash = HashPassword(DemoPassword);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // ===== Members — one per role, so both roles are demonstrable =====
        var bride = new Member
        {
            FullName = "שם מלא 1",
            Email = DemoBrideEmail,
            PasswordHash = passwordHash,
            Role = UserRole.Bride,
            CreatedAtUtc = DateTime.UtcNow
        };
        var vendorOwner = new Member
        {
            FullName = "שם מלא 2",
            Email = DemoVendorEmail,
            PasswordHash = passwordHash,
            Role = UserRole.Vendor,
            CreatedAtUtc = DateTime.UtcNow
        };
        var admin = new Member
        {
            FullName = "שם מלא 3",
            Email = DemoAdminEmail,
            PasswordHash = passwordHash,
            Role = UserRole.Admin,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.Members.AddRange(bride, vendorOwner, admin);
        await db.SaveChangesAsync(ct);

        // ===== Wedding =====
        db.Weddings.Add(new Wedding
        {
            BrideId = bride.Id,
            EngagementDate = today,
            WeddingDate = today.AddDays(90)
        });
        await db.SaveChangesAsync(ct);

        // ===== Categories =====
        var dresses = new Category { Name = "שמלות" };
        var wigs = new Category { Name = "פאות" };
        var halls = new Category { Name = "אולמות" };
        var photo = new Category { Name = "צילום" };
        db.Categories.AddRange(new[] { dresses, wigs, halls, photo });
        await db.SaveChangesAsync(ct);

        // ===== Tags (many-to-many with Vendor) =====
        var tagPremium = new Tag { Name = "פרימיום" };
        var tagBoutique = new Tag { Name = "בוטיק" };
        var tagBudget = new Tag { Name = "חסכוני" };
        foreach (var t in new[] { tagPremium, tagBoutique, tagBudget })
            db.Tags.Add(t);
        await db.SaveChangesAsync(ct);

        // ===== Vendors — one per category. Names are descriptive, not real businesses. =====
        var dressVendor = new Vendor
        {
            Name = "סטודיו שמלות",
            Phone = "000-0000001",
            Address = "כתובת 1",
            CategoryId = dresses.Id,
            OwnerMemberId = vendorOwner.Id,
            Tags = { tagPremium, tagBoutique }
        };
        var wigVendor = new Vendor
        {
            Name = "סטודיו פאות",
            Phone = "000-0000002",
            Address = "כתובת 2",
            CategoryId = wigs.Id,
            OwnerMemberId = vendorOwner.Id,
            Tags = { tagBoutique }
        };
        var hallVendor = new Vendor
        {
            Name = "אולם אירועים",
            Phone = "000-0000003",
            Address = "כתובת 3",
            CategoryId = halls.Id,
            OwnerMemberId = vendorOwner.Id,
            Tags = { tagPremium }
        };
        var photoVendor = new Vendor
        {
            Name = "סטודיו צילום",
            Phone = "000-0000004",
            Address = "כתובת 4",
            CategoryId = photo.Id,
            OwnerMemberId = vendorOwner.Id,
            Tags = { tagBudget }
        };
        db.Vendors.AddRange(new[] { dressVendor, wigVendor, hallVendor, photoVendor });
        await db.SaveChangesAsync(ct);

        // ===== ServiceSlots — 3 future available slots per vendor = 12 total =====
        // שעון ישראל = UTC+2 (חורף) או UTC+3 (קיץ). אנחנו לא מניחים אזור זמן של השרת;
        // בונים את הזמן בשעון ישראל וממירים ל-UTC מפורשות. הערכה: UTC+2 (חורף).
        var israelOffset = TimeSpan.FromHours(2);
        var vendors = new[] { dressVendor, wigVendor, hallVendor, photoVendor };
        var slots = new List<ServiceSlot>();
        for (var v = 0; v < vendors.Length; v++)
        {
            for (var s = 0; s < 3; s++)
            {
                var daysAhead = 2 + s * 2 + v;
                // 09:00 / 12:00 / 15:00 שעון ישראל, כתאריך-ושעה נאיבי
                var naiveIsraelLocal = today.AddDays(daysAhead).ToDateTime(new TimeOnly(9 + s * 3, 0));
                var startUtc = DateTime.SpecifyKind(naiveIsraelLocal - israelOffset, DateTimeKind.Utc);

                slots.Add(new ServiceSlot
                {
                    VendorId = vendors[v].Id,
                    StartTimeUtc = startUtc,
                    EndTimeUtc = startUtc.AddHours(2),
                    Status = SlotStatus.Available
                });
            }
        }
        db.ServiceSlots.AddRange(slots);
        await db.SaveChangesAsync(ct);

        // ===== BrideTasks — four tasks spread over the engagement period =====
        var tasks = new[]
        {
            new BrideTask
            {
                WeddingId = (await db.Weddings.FirstAsync(ct)).Id,
                Title = "בדיקת שמלה",
                EstimatedHours = 2,
                DueDate = today.AddDays(14),
                PreferredPartOfDay = PartOfDay.Morning,
                PreferredHour = 9,
                Status = TaskStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            },
            new BrideTask
            {
                WeddingId = (await db.Weddings.FirstAsync(ct)).Id,
                Title = "מדידת פאה",
                EstimatedHours = 1,
                DueDate = today.AddDays(28),
                PreferredPartOfDay = PartOfDay.Noon,
                PreferredHour = 13,
                Status = TaskStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            },
            new BrideTask
            {
                WeddingId = (await db.Weddings.FirstAsync(ct)).Id,
                Title = "פגישה עם צלם",
                EstimatedHours = 3,
                DueDate = today.AddDays(45),
                PreferredPartOfDay = PartOfDay.Afternoon,
                PreferredHour = null,
                Status = TaskStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            },
            new BrideTask
            {
                WeddingId = (await db.Weddings.FirstAsync(ct)).Id,
                Title = "סיור באולם",
                EstimatedHours = 2,
                DueDate = today.AddDays(60),
                PreferredPartOfDay = PartOfDay.Evening,
                PreferredHour = 18,
                Status = TaskStatus.Completed,   // אחת שהושלמה — להדגמת הארכיון
                CreatedAtUtc = DateTime.UtcNow
            }
        };
        db.BrideTasks.AddRange(tasks);
        await db.SaveChangesAsync(ct);

        // ===== Reminder linked to the first task =====
        db.Reminders.Add(new Reminder
        {
            BrideId = bride.Id,
            TaskId = tasks[0].Id,
            Message = "תזכורת: בדיקת שמלה מתקרבת",
            RemindAtUtc = DateTime.UtcNow.AddDays(7),
            IsActive = true
        });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Same format as AuthService.HashPassword: "base64(salt).base64(pbkdf2-sha256-100k-32)"</summary>
    private static string HashPassword(string password)
    {
        var salt = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
        var hash = System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(
            System.Text.Encoding.UTF8.GetBytes(password), salt,
            100_000, System.Security.Cryptography.HashAlgorithmName.SHA256, 32);
        return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }
}
