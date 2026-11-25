using KdamChatuna.Core.Entities;
using TaskStatus = KdamChatuna.Core.Enums.TaskStatus;

namespace KdamChatuna.Core.Interfaces.Repositories;

public interface ITaskRepository : IRepository<BrideTask>
{
    Task<(List<BrideTask> Items, int Total)> GetPagedAsync(
        int brideId, string? status, int page, int pageSize, CancellationToken ct = default);

    /// <summary>
    /// משימות של הכלה בטווח תאריכי יעד (כולל). statuses=null → כל הסטטוסים.
    /// ברירת המחדל של הרשימה הראשית (ללא ארכיון) = Pending + InProgress.
    /// </summary>
    Task<List<BrideTask>> GetForCalendarAsync(
        int brideId, DateOnly? from, DateOnly? to, IReadOnlyCollection<TaskStatus>? statuses,
        CancellationToken ct = default);
}