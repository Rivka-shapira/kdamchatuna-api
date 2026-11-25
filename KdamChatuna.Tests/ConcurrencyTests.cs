using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Data;
using KdamChatuna.Data.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KdamChatuna.Tests;

public class ConcurrencyTests
{
    [Fact]
    public async Task TwoContexts_SameSlot_SecondSave_ThrowsConcurrencyException()
    {
        // SQLite בקובץ זמני — לא InMemory, כי InMemory לא אוכף concurrency token
        var dbFile = Path.Combine(Path.GetTempPath(), $"kdtest_{Guid.NewGuid():N}.db");
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={dbFile}")
            .Options;

        // הכנת הנתונים
        using (var setup = new AppDbContext(options))
        {
            setup.Database.EnsureCreated();

            setup.Members.Add(new Member
            {
                Id = 1,
                FullName = "כלה",
                Email = "b@test.com",
                PasswordHash = "x",
                Role = UserRole.Bride,
                CreatedAtUtc = DateTime.UtcNow
            });
            setup.Categories.Add(new Category { Id = 1, Name = "שמלה" });
            setup.Vendors.Add(new Vendor { Id = 1, Name = "סטודיו", CategoryId = 1, OwnerMemberId = 1 });
            setup.ServiceSlots.Add(new ServiceSlot
            {
                Id = 1,
                VendorId = 1,
                StartTimeUtc = DateTime.UtcNow.AddDays(1),
                EndTimeUtc = DateTime.UtcNow.AddDays(1).AddHours(2),
                Status = SlotStatus.Available
            });
            await setup.SaveChangesAsync();
        }

        // שני הקשרים נפרדים — בדיוק כמו שתי כלות אמיתיות
        using var ctxA = new AppDbContext(options);
        using var ctxB = new AppDbContext(options);

        var slotA = await ctxA.ServiceSlots.FirstAsync(s => s.Id == 1);
        var slotB = await ctxB.ServiceSlots.FirstAsync(s => s.Id == 1);

        // A תופסת — מצליח
        slotA.Status = SlotStatus.Booked;
        await ctxA.SaveChangesAsync();

        // B תופסת — מתנגש
        slotB.Status = SlotStatus.Booked;

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            async () => await ctxB.SaveChangesAsync());

        SqliteConnection.ClearAllPools();
        if (File.Exists(dbFile)) File.Delete(dbFile);
    }
}