using KdamChatuna.Core.Common;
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
/// בדיקות TaskService.GetCalendarAsync — לוח שנה וארכיון.
/// </summary>
public class TaskServiceTests
{
    private const int BrideId = 1;
    private static readonly DateOnly Today = IsraelTime.ToIsraelDate(DateTime.UtcNow);

    private static AutoMapper.IMapper Mapper()
    {
        var cfg = new AutoMapper.MapperConfiguration(
            c => c.AddProfile<KdamChatuna.Service.Mapping.MappingProfile>(),
            NullLoggerFactory.Instance);
        return cfg.CreateMapper();
    }

    private static BrideTask MakeTask(int id, DateOnly due, TaskStatus status = TaskStatus.Pending) => new()
    {
        Id = id,
        WeddingId = 1,
        Title = $"משימה {id}",
        EstimatedHours = 2,
        DueDate = due,
        PreferredPartOfDay = PartOfDay.Morning,
        Status = status,
        CreatedAtUtc = DateTime.UtcNow
    };

    private static TaskService Build(
        List<BrideTask>? tasks = null,
        IReadOnlyCollection<TaskStatus>? capturedStatuses = null,
        Wedding? wedding = null)
    {
        // ה-Repository האמיתי מסנן; כאן מחזירים את הרשימה כפי שהיא (הבדיקה של
        // הפרסור "Pending,InProgress" מול הרשימה הזו היא הלב של הבדיקה).
        var repo = new Mock<ITaskRepository>();
        repo.Setup(r => r.GetForCalendarAsync(
                It.IsAny<int>(), It.IsAny<DateOnly?>(), It.IsAny<DateOnly?>(),
                It.IsAny<IReadOnlyCollection<TaskStatus>?>(), It.IsAny<CancellationToken>()))
            .Returns<int, DateOnly?, DateOnly?, IReadOnlyCollection<TaskStatus>?, CancellationToken>(
                (_, from, to, statuses, _) =>
                {
                    var q = (tasks ?? new List<BrideTask>()).AsEnumerable();
                    if (from.HasValue) q = q.Where(t => t.DueDate >= from.Value);
                    if (to.HasValue) q = q.Where(t => t.DueDate <= to.Value);
                    if (statuses is { Count: > 0 }) q = q.Where(t => statuses.Contains(t.Status));
                    return Task.FromResult(q.OrderBy(t => t.DueDate).ToList());
                });

        var weddings = new Mock<IRepository<Wedding>>();
        weddings.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Wedding, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(wedding ?? new Wedding { Id = 1, BrideId = BrideId });

        return new TaskService(
            repo.Object,
            weddings.Object,
            new Mock<IRepository<Appointment>>().Object,
            new Mock<ISlotRepository>().Object,
            Mapper());
    }

    [Fact]
    public async Task GetCalendar_NoWedding_ReturnsNotFound()
    {
        var weddings = new Mock<IRepository<Wedding>>();
        weddings.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Wedding, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Wedding?)null);

        var svc = new TaskService(
            new Mock<ITaskRepository>().Object,
            weddings.Object,
            new Mock<IRepository<Appointment>>().Object,
            new Mock<ISlotRepository>().Object,
            Mapper());

        var result = await svc.GetCalendarAsync(BrideId, null, null, null);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task GetCalendar_ArchiveFilter_ReturnsOnlyCompleted()
    {
        var svc = Build(new List<BrideTask>
        {
            MakeTask(1, Today, TaskStatus.Pending),
            MakeTask(2, Today.AddDays(-3), TaskStatus.Completed),
            MakeTask(3, Today.AddDays(-5), TaskStatus.Completed)
        });

        var result = await svc.GetCalendarAsync(BrideId, null, null, "Completed");

        Assert.Equal(2, result.Value!.Count);
        Assert.All(result.Value!, t => Assert.Equal("Completed", t.Status));
    }

    [Fact]
    public async Task GetCalendar_MultipleStatuses_ParsesCommaSeparatedList()
    {
        var svc = Build(new List<BrideTask>
        {
            MakeTask(1, Today, TaskStatus.Pending),
            MakeTask(2, Today, TaskStatus.InProgress),
            MakeTask(3, Today, TaskStatus.Completed),
            MakeTask(4, Today, TaskStatus.Cancelled)
        });

        var result = await svc.GetCalendarAsync(BrideId, null, null, "Pending,InProgress");

        Assert.Equal(2, result.Value!.Count);
    }

    [Fact]
    public async Task GetCalendar_UnknownStatusTokens_FallsBackToAll()
    {
        // פרסור נכשל לגמרי → לא מחזירים רשימה ריקה מטעה, אלא הכל
        var svc = Build(new List<BrideTask>
        {
            MakeTask(1, Today, TaskStatus.Pending),
            MakeTask(2, Today, TaskStatus.Completed)
        });

        var result = await svc.GetCalendarAsync(BrideId, null, null, "NotAStatus,Whatever");

        Assert.Equal(2, result.Value!.Count);
    }

    [Fact]
    public async Task GetCalendar_PastPendingTask_IsOverdue()
    {
        var svc = Build(new List<BrideTask>
        {
            MakeTask(1, Today.AddDays(-2), TaskStatus.Pending)
        });

        var result = await svc.GetCalendarAsync(BrideId, null, null, "Pending");

        Assert.True(result.Value![0].IsOverdue);
    }

    [Fact]
    public async Task GetCalendar_PastCompletedTask_IsNotOverdue()
    {
        var svc = Build(new List<BrideTask>
        {
            MakeTask(1, Today.AddDays(-2), TaskStatus.Completed)
        });

        var result = await svc.GetCalendarAsync(BrideId, null, null, "Completed");

        Assert.False(result.Value![0].IsOverdue);
    }

    [Fact]
    public async Task GetCalendar_TodayTask_IsNotOverdue()
    {
        var svc = Build(new List<BrideTask>
        {
            MakeTask(1, Today, TaskStatus.Pending)
        });

        var result = await svc.GetCalendarAsync(BrideId, null, null, "Pending");

        Assert.False(result.Value![0].IsOverdue);
    }

    [Fact]
    public async Task GetCalendar_DateRange_FiltersToWindow()
    {
        var svc = Build(new List<BrideTask>
        {
            MakeTask(1, Today),                 // בתוך
            MakeTask(2, Today.AddDays(10)),     // בתוך
            MakeTask(3, Today.AddDays(60))      // מחוץ
        });

        var result = await svc.GetCalendarAsync(
            BrideId, Today, Today.AddDays(30), null);

        Assert.Equal(2, result.Value!.Count);
        Assert.DoesNotContain(result.Value!, t => t.Id == 3);
    }

    [Fact]
    public async Task GetCalendar_NoStatusFilter_ReturnsAll()
    {
        var svc = Build(new List<BrideTask>
        {
            MakeTask(1, Today, TaskStatus.Pending),
            MakeTask(2, Today, TaskStatus.Completed),
            MakeTask(3, Today, TaskStatus.Cancelled)
        });

        var result = await svc.GetCalendarAsync(BrideId, null, null, null);

        Assert.Equal(3, result.Value!.Count);
    }
}
