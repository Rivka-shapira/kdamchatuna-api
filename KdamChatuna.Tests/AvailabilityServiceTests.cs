using KdamChatuna.Core.Common;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Repositories;
using KdamChatuna.Service.Services;
using Moq;
using System.Linq.Expressions;
using TaskStatus = KdamChatuna.Core.Enums.TaskStatus;

namespace KdamChatuna.Tests;

/// <summary>
/// בדיקות AvailabilityService — הסינון לפי משך, חלק היום ותאריך היעד.
/// Fixture: כלה #1 עם חתונה (Id=10), משימה (Id=5) של 3 שעות, יעד +10 ימים.
/// </summary>
public class AvailabilityServiceTests
{
    private const int BrideId = 1;
    private const int WeddingId = 10;
    private const int TaskId = 5;
    private static readonly DateOnly DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10));
    private static readonly DateTime DueUtc =
        new(DueDate.Year, DueDate.Month, DueDate.Day, 23, 59, 59, DateTimeKind.Utc);

    /// <summary>בונה ServiceSlot ע"י שעה מקומית בישראל (UTC+2) — קריא יותר מ-UTC גולמי.</summary>
    private static ServiceSlot Slot(int id, int israelHour, double durationHours, int dayOffset = 1)
    {
        var localStart = DateTime.UtcNow.Date.AddDays(dayOffset).AddHours(israelHour);
        var startUtc = DateTime.SpecifyKind(localStart - TimeSpan.FromHours(2), DateTimeKind.Utc);
        return new ServiceSlot
        {
            Id = id,
            VendorId = 100,
            StartTimeUtc = startUtc,
            EndTimeUtc = startUtc.AddHours(durationHours),
            Status = SlotStatus.Available,
            Version = Guid.NewGuid(),
            Vendor = new Vendor
            {
                Id = 100,
                Name = "בעלת מקצוע 1",
                Phone = "050-0000000",
                Category = new Category { Id = 1, Name = "קטגוריה 1" }
            }
        };
    }

    private static AvailabilityService Build(
        IEnumerable<ServiceSlot> slots,
        Wedding? wedding = null,
        BrideTask? task = null)
    {
        var slotRepo = new Mock<ISlotRepository>();
        slotRepo.Setup(r => r.GetAvailableSlotsAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(slots.ToList());

        var weddings = new Mock<IRepository<Wedding>>();
        weddings.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Wedding, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(wedding ?? new Wedding { Id = WeddingId, BrideId = BrideId });

        var tasks = new Mock<IRepository<BrideTask>>();
        tasks.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<BrideTask, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(task ?? new BrideTask
            {
                Id = TaskId,
                WeddingId = WeddingId,
                Title = "משימה 1",
                EstimatedHours = 3,
                DueDate = DueDate,
                PreferredPartOfDay = PartOfDay.Morning,
                Status = TaskStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            });

        return new AvailabilityService(slotRepo.Object, weddings.Object, tasks.Object);
    }

    [Fact]
    public async Task GetAvailable_NoWedding_ReturnsNotFound()
    {
        var weddings = new Mock<IRepository<Wedding>>();
        weddings.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Wedding, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Wedding?)null);

        var svc = new AvailabilityService(
            new Mock<ISlotRepository>().Object,
            weddings.Object,
            new Mock<IRepository<BrideTask>>().Object);

        var result = await svc.GetAvailableAsync(BrideId, TaskId, null, null, null);

        Assert.Equal(ResultStatus.NotFound, result.Status);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task GetAvailable_TaskNotFound_ReturnsNotFound()
    {
        var weddings = new Mock<IRepository<Wedding>>();
        weddings.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Wedding, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Wedding { Id = WeddingId, BrideId = BrideId });
        var tasks = new Mock<IRepository<BrideTask>>();
        tasks.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<BrideTask, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((BrideTask?)null);

        var real = new AvailabilityService(new Mock<ISlotRepository>().Object, weddings.Object, tasks.Object);

        var result = await real.GetAvailableAsync(BrideId, 999, null, null, null);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task GetAvailable_TaskOfAnotherBride_ReturnsForbidden()
    {
        var weddings = new Mock<IRepository<Wedding>>();
        weddings.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Wedding, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Wedding { Id = WeddingId, BrideId = BrideId });

        var tasks = new Mock<IRepository<BrideTask>>();
        tasks.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<BrideTask, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BrideTask
            {
                Id = TaskId,
                WeddingId = 999,          // חתונה של מישהי אחרת
                Title = "משימה 1",
                EstimatedHours = 3,
                DueDate = DueDate,
                PreferredPartOfDay = PartOfDay.Morning,
                Status = TaskStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            });

        var real = new AvailabilityService(new Mock<ISlotRepository>().Object, weddings.Object, tasks.Object);

        var result = await real.GetAvailableAsync(BrideId, TaskId, null, null, null);

        Assert.Equal(ResultStatus.Forbidden, result.Status);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task GetAvailable_FiltersSlotsShorterThanTaskDuration()
    {
        // משימה דורשת 3 שעות. שלושה סלוטים: 1ש', 2ש', 4ש' — רק האחרון עובר.
        var svc = Build(new[]
        {
            Slot(id: 1, israelHour: 9, durationHours: 1),
            Slot(id: 2, israelHour: 11, durationHours: 2),
            Slot(id: 3, israelHour: 14, durationHours: 4)
        });

        var result = await svc.GetAvailableAsync(BrideId, TaskId, null, null, null);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!);
        Assert.Equal(3, result.Value![0].SlotId);
        Assert.Equal(4, result.Value[0].DurationHours);
    }

    [Fact]
    public async Task GetAvailable_FiltersByPartOfDay()
    {
        // ישראל: 09 = בוקר, 12 = צהריים, 16 = אחר הצהריים, 20 = ערב
        var svc = Build(new[]
        {
            Slot(id: 1, israelHour: 9, durationHours: 3),
            Slot(id: 2, israelHour: 12, durationHours: 3),
            Slot(id: 3, israelHour: 16, durationHours: 3),
            Slot(id: 4, israelHour: 20, durationHours: 3)
        });

        var result = await svc.GetAvailableAsync(BrideId, TaskId, null, null, "Noon");

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!);
        Assert.Equal(2, result.Value![0].SlotId);
    }

    [Fact]
    public async Task GetAvailable_WithUnknownPartOfDay_ReturnsEmptyButSuccess()
    {
        // Enum.TryParse נכשל → הסינון לא מתאים לאף סלוט → רשימה ריקה, לא שגיאה
        var svc = Build(new[] { Slot(id: 1, israelHour: 9, durationHours: 3) });

        var result = await svc.GetAvailableAsync(BrideId, TaskId, null, null, "NotAPart");

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value!);
    }

    [Fact]
    public async Task GetAvailable_ExplicitDateTo_IsHonoredBeyondTaskDueDate()
    {
        // טווח מפורש מהמשתמשת — מכובד גם אם הוא חורג מתאריך היעד.
        // תאריך היעד הוא המלצה, לא גדר: הכלה רשאית לקבוע פגישה אחרי מועד היעד.
        DateTime? capturedFrom = null, capturedTo = null;
        var slotRepo = new Mock<ISlotRepository>();
        slotRepo.Setup(r => r.GetAvailableSlotsAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .Callback<DateTime, DateTime, CancellationToken>((f, t, _) => { capturedFrom = f; capturedTo = t; })
            .ReturnsAsync(new List<ServiceSlot>());

        var weddings = new Mock<IRepository<Wedding>>();
        weddings.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Wedding, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Wedding { Id = WeddingId, BrideId = BrideId });
        var tasks = new Mock<IRepository<BrideTask>>();
        tasks.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<BrideTask, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BrideTask
            {
                Id = TaskId,
                WeddingId = WeddingId,
                Title = "משימה 1",
                EstimatedHours = 3,
                DueDate = DueDate,
                PreferredPartOfDay = PartOfDay.Morning,
                Status = TaskStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            });

        var svc = new AvailabilityService(slotRepo.Object, weddings.Object, tasks.Object);

        var requestedTo = DueDate.AddDays(30);
        await svc.GetAvailableAsync(BrideId, TaskId,
            dateFrom: null,
            dateTo: requestedTo,   // מפורש, אחרי היעד
            partOfDay: null);

        Assert.NotNull(capturedTo);
        // הטווח המבוקש מכובד (עד סוף אותו יום) — לא נחתך לתאריך היעד
        Assert.Equal(new DateTime(requestedTo.Year, requestedTo.Month, requestedTo.Day, 23, 59, 59, DateTimeKind.Utc),
            capturedTo);
        Assert.NotNull(capturedFrom);
        Assert.True(capturedFrom <= capturedTo);
    }

    [Fact]
    public async Task GetAvailable_NoDateTo_WithPastDueDate_SearchesForwardOneMonth()
    {
        // ללא טווח מפורש ותאריך יעד שכבר עבר — מחפשים חודש קדימה, אחרת
        // כל משימה שעבר זמנה הייתה מחזירה "אין חלונות" לתמיד.
        DateTime? capturedTo = null;
        var slotRepo = new Mock<ISlotRepository>();
        slotRepo.Setup(r => r.GetAvailableSlotsAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .Callback<DateTime, DateTime, CancellationToken>((f, t, _) => { capturedTo = t; })
            .ReturnsAsync(new List<ServiceSlot>());

        var weddings = new Mock<IRepository<Wedding>>();
        weddings.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Wedding, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Wedding { Id = WeddingId, BrideId = BrideId });
        var tasks = new Mock<IRepository<BrideTask>>();
        tasks.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<BrideTask, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BrideTask
            {
                Id = TaskId,
                WeddingId = WeddingId,
                Title = "משימה 1",
                EstimatedHours = 2,
                DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-60)),   // לפני חודשיים
                PreferredPartOfDay = PartOfDay.Morning,
                Status = TaskStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            });

        var svc = new AvailabilityService(slotRepo.Object, weddings.Object, tasks.Object);
        await svc.GetAvailableAsync(BrideId, TaskId, null, null, null);

        Assert.NotNull(capturedTo);
        // הטווח נקבע קדימה מהרגע, לא לתאריך היעד שעבר
        Assert.True(capturedTo > DateTime.UtcNow.AddDays(29), $"capturedTo={capturedTo:o}");
        Assert.True(capturedTo < DateTime.UtcNow.AddDays(32), $"capturedTo={capturedTo:o}");
    }

    [Fact]
    public async Task GetAvailable_ProjectionIncludesVendorDetails()
    {
        var svc = Build(new[] { Slot(id: 7, israelHour: 10, durationHours: 5) });

        var result = await svc.GetAvailableAsync(BrideId, TaskId, null, null, null);

        var dto = Assert.Single(result.Value!);
        Assert.Equal(7, dto.SlotId);
        Assert.Equal(100, dto.VendorId);
        Assert.Equal("בעלת מקצוע 1", dto.VendorName);
        Assert.Equal("קטגוריה 1", dto.CategoryName);
        Assert.Equal("050-0000000", dto.VendorPhone);
        Assert.Equal(5, dto.DurationHours);
    }
}
