using AutoMapper;
using KdamChatuna.Core.Common;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Data;
using KdamChatuna.Data.Repositories;
using KdamChatuna.Service.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TaskStatus = KdamChatuna.Core.Enums.TaskStatus;
namespace KdamChatuna.Tests;

public class BookingServiceTests
{
    private static AppDbContext CreateContext(string dbFile)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={dbFile}")
            .Options;

        var ctx = new AppDbContext(options);
        ctx.Database.EnsureCreated();
        return ctx;
    }

    private static async Task SeedAsync(AppDbContext ctx, SlotStatus slotStatus)
    {
        ctx.Members.Add(new Member
        {
            Id = 1,
            FullName = "שרה",
            Email = "s@test.com",
            PasswordHash = "x",
            Role = UserRole.Bride,
            CreatedAtUtc = DateTime.UtcNow
        });
        ctx.Categories.Add(new Category { Id = 1, Name = "שמלה" });
        ctx.Vendors.Add(new Vendor { Id = 1, Name = "סטודיו", CategoryId = 1, OwnerMemberId = 1 });
        ctx.ServiceSlots.Add(new ServiceSlot
        {
            Id = 1,
            VendorId = 1,
            StartTimeUtc = DateTime.UtcNow.AddDays(1),
            EndTimeUtc = DateTime.UtcNow.AddDays(1).AddHours(3),
            Status = slotStatus
        });
        ctx.Weddings.Add(new Wedding
        {
            Id = 1,
            BrideId = 1,
            EngagementDate = DateOnly.FromDateTime(DateTime.UtcNow),
            WeddingDate = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(3))
        });
        ctx.BrideTasks.Add(new BrideTask
        {
            Id = 1,
            WeddingId = 1,
            Title = "מדידת שמלה",
            EstimatedHours = 3,
            DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)),
            PreferredPartOfDay = PartOfDay.Morning,
            Status = TaskStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        });
        await ctx.SaveChangesAsync();
    }

    private static IMapper CreateMapper()
    {
        var cfg = new MapperConfiguration(
            c => c.AddProfile<KdamChatuna.Service.Mapping.MappingProfile>(),
            Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance);
        cfg.AssertConfigurationIsValid();
        return cfg.CreateMapper();
    }

    private static BookingService BuildService(AppDbContext ctx) =>
        new(new SlotRepository(ctx),
            new Repository<Appointment>(ctx),
            new Repository<BrideTask>(ctx),
            new Repository<Wedding>(ctx),
            CreateMapper(),
            NullLogger<BookingService>.Instance);

    [Fact]
    public async Task BookAsync_WhenSlotAvailable_ReturnsCreated()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"kd_{Guid.NewGuid():N}.db");

        using var ctx = CreateContext(dbFile);
        await SeedAsync(ctx, SlotStatus.Available);

        var service = BuildService(ctx);
        var result = await service.BookAsync(slotId: 1, brideId: 1, brideTaskId: 1);

        Assert.True(result.IsSuccess);
        Assert.Equal(ResultStatus.Created, result.Status);

        var slot = await ctx.ServiceSlots.AsNoTracking().FirstAsync(s => s.Id == 1);
        Assert.Equal(SlotStatus.Booked, slot.Status);

        SqliteConnection.ClearAllPools();
        if (File.Exists(dbFile)) File.Delete(dbFile);
    }

    [Fact]
    public async Task BookAsync_WhenSlotAlreadyBooked_ReturnsConflict()
    {
        var dbFile = Path.Combine(Path.GetTempPath(), $"kd_{Guid.NewGuid():N}.db");

        using var ctx = CreateContext(dbFile);
        await SeedAsync(ctx, SlotStatus.Booked);   // הסלוט תפוס מראש

        var service = BuildService(ctx);
        var result = await service.BookAsync(slotId: 1, brideId: 1, brideTaskId: 1);

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultStatus.Conflict, result.Status);

        SqliteConnection.ClearAllPools();
        if (File.Exists(dbFile)) File.Delete(dbFile);
    }
}