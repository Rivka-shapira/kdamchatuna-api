using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Tasks;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Repositories;
using KdamChatuna.Service.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Linq.Expressions;
using TaskStatus = KdamChatuna.Core.Enums.TaskStatus;

namespace KdamChatuna.Tests;

/// <summary>
/// בדיקות התנגשות שעות: לא ניתן ליצור שתי משימות באותו יום באותה שעה,
/// ולא משימה על גבי פגישה שנקבעה. הבדיקה בשרת — הלקוח רק מציג.
/// </summary>
public class TaskHourClashTests
{
    private const int BrideId = 1;
    private const int WeddingId = 10;
    private static readonly DateOnly Due = dateOnly(DateTime.UtcNow.AddDays(20));
    private static readonly DateOnly Wedding = dateOnly(DateTime.UtcNow.AddDays(60));

    private static DateOnly dateOnly(DateTime d) => DateOnly.FromDateTime(d);

    private static AutoMapper.IMapper Mapper()
    {
        var cfg = new AutoMapper.MapperConfiguration(
            c => c.AddProfile<KdamChatuna.Service.Mapping.MappingProfile>(),
            NullLoggerFactory.Instance);
        return cfg.CreateMapper();
    }

    private static BrideTask Existing(int id, int hour, int hours, string title) => new()
    {
        Id = id,
        WeddingId = WeddingId,
        Title = title,
        EstimatedHours = hours,
        DueDate = Due,
        PreferredHour = hour,
        PreferredPartOfDay = PartOfDay.Morning,
        Status = TaskStatus.Pending,
        CreatedAtUtc = DateTime.UtcNow
    };

    private static TaskService Build(
        IEnumerable<BrideTask>? existing = null,
        IEnumerable<Appointment>? appts = null,
        ServiceSlot? slot = null)
    {
        var tasks = new Mock<ITaskRepository>();
        // רשימת המשימות הקיימות — עם הערכה בכל קריאה (הבדיקות משנות
        // סטטוס אחרי הבנייה, כמו משימה מבוטלת).
        var pool = (existing ?? Array.Empty<BrideTask>()).ToList();
        tasks.Setup(r => r.GetByDueDateAsync(It.IsAny<int>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => pool.Where(t => t.Status != TaskStatus.Cancelled).ToList());
        tasks.Setup(r => r.AddAsync(It.IsAny<BrideTask>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        tasks.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var weddings = new Mock<IRepository<Wedding>>();
        weddings.Setup(r => r.FirstOrDefaultAsync(
                It.IsAny<Expression<Func<Wedding, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Wedding { Id = WeddingId, BrideId = BrideId, WeddingDate = Wedding });

        var appointments = new Mock<IRepository<Appointment>>();
        appointments.Setup(r => r.ListAsync(
                It.IsAny<Expression<Func<Appointment, bool>>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((appts ?? Array.Empty<Appointment>()).ToList());

        var slots = new Mock<ISlotRepository>();
        slots.Setup(r => r.GetWithVendorAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(slot);

        return new TaskService(tasks.Object, weddings.Object, appointments.Object, slots.Object, Mapper());
    }

    private static CreateTaskRequest Request(int? hour, int hours = 1, DateOnly? date = null) => new()
    {
        Title = "משימה חדשה",
        EstimatedHours = hours,
        DueDate = date ?? Due,
        PreferredPartOfDay = (int)PartOfDay.Morning,
        PreferredHour = hour
    };

    [Fact]
    public async Task Create_SameHourAsExistingTask_ReturnsConflict()
    {
        var svc = Build(new[] { Existing(1, 10, 1, "משימה קיימת") });

        var result = await svc.CreateAsync(Request(10), BrideId);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.Contains("10:00", result.Error);
        Assert.Contains("משימה קיימת", result.Error);
    }

    [Fact]
    public async Task Create_DifferentHour_Succeeds()
    {
        var svc = Build(new[] { Existing(1, 10, 1, "משימה קיימת") });

        var result = await svc.CreateAsync(Request(11), BrideId);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Create_StartsInsideExistingTaskSpan_ReturnsConflict()
    {
        // משימה קיימת של 3 שעות מ-9:00 תופסת 9, 10, 11.
        var svc = Build(new[] { Existing(1, 9, 3, "משימה ארוכה") });

        var result = await svc.CreateAsync(Request(11), BrideId);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.Contains("11:00", result.Error);
    }

    [Fact]
    public async Task Create_LongTaskThatOverrunsExistingOne_ReturnsConflict()
    {
        // משימה חדשה של שעתיים מ-9:00 נתקלת במשימה קיימת ב-10:00.
        var svc = Build(new[] { Existing(1, 10, 1, "משימה קיימת") });

        var result = await svc.CreateAsync(Request(9, hours: 2), BrideId);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.Contains("10:00", result.Error);
    }

    [Fact]
    public async Task Create_CancelledTaskDoesNotBlockTheHour()
    {
        var cancelled = Existing(1, 10, 1, "משימה מבוטלת");
        cancelled.Status = TaskStatus.Cancelled;
        var svc = Build(new[] { cancelled });

        var result = await svc.CreateAsync(Request(10), BrideId);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Create_AppointmentAtHour_ReturnsConflict()
    {
        // פגישה 10:00–12:00 בשעון ישראל → תופסת גם 10 וגם 11.
        var startUtc = IsraelTime.FromIsraelLocal(Due.ToDateTime(new TimeOnly(10, 0)));
        var slot = new ServiceSlot
        {
            Id = 50,
            VendorId = 3,
            StartTimeUtc = startUtc,
            EndTimeUtc = startUtc.AddHours(2),
            Status = SlotStatus.Booked,
            Version = Guid.NewGuid(),
            Vendor = new Vendor { Id = 3, Name = "בעלת מקצוע 1", Phone = "050-0000000" }
        };
        var svc = Build(
            existing: Array.Empty<BrideTask>(),
            appts: new[] { new Appointment { Id = 1, BrideId = BrideId, SlotId = 50, BrideTaskId = 2, CreatedAtUtc = DateTime.UtcNow } },
            slot: slot);

        var result = await svc.CreateAsync(Request(11), BrideId);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.Contains("פגישה", result.Error);
        Assert.Contains("בעלת מקצוע 1", result.Error);
    }

    [Fact]
    public async Task Create_HourOutOfRange_ReturnsBadRequest()
    {
        var svc = Build();

        var result = await svc.CreateAsync(Request(25), BrideId);

        Assert.Equal(ResultStatus.BadRequest, result.Status);
    }

    [Fact]
    public async Task Create_NoHour_SkipsClashCheck()
    {
        // משימה בלי שעה אינה תופסת שעה — ולכן לא מתנגשת עם כלום.
        var svc = Build(new[] { Existing(1, 10, 2, "משימה קיימת") });

        var result = await svc.CreateAsync(Request(null), BrideId);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task GetBusyHours_ReturnsTaskAndAppointmentHoursSorted()
    {
        var startUtc = IsraelTime.FromIsraelLocal(Due.ToDateTime(new TimeOnly(14, 0)));
        var slot = new ServiceSlot
        {
            Id = 51, VendorId = 3, StartTimeUtc = startUtc, EndTimeUtc = startUtc.AddHours(1),
            Status = SlotStatus.Booked, Version = Guid.NewGuid(),
            Vendor = new Vendor { Id = 3, Name = "בעלת מקצוע 2", Phone = "050-0000000" }
        };
        var svc = Build(
            existing: new[] { Existing(1, 9, 2, "משימה קיימת") },
            appts: new[] { new Appointment { Id = 2, BrideId = BrideId, SlotId = 51, BrideTaskId = 1, CreatedAtUtc = DateTime.UtcNow } },
            slot: slot);

        var result = await svc.GetBusyHoursAsync(BrideId, Due);

        Assert.True(result.IsSuccess);
        var hours = result.Value!.Select(b => b.Hour).ToList();
        Assert.Equal(new[] { 9, 10, 14 }, hours);
        Assert.Equal("task", result.Value![0].Kind);
        Assert.Equal("appointment", result.Value![2].Kind);
    }
}
