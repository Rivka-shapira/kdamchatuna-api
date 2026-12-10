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

    /// <summary>
    /// משימות פתוחות של הכלה ביום יעד מסוים. משמש לבדיקת התנגשות שעות:
    /// שתי משימות באותו יום, בלוח הזמנים אותה שעה, אינן אפשריות.
    /// </summary>
    Task<List<BrideTask>> GetByDueDateAsync(
        int brideId, DateOnly dueDate, CancellationToken ct = default);
}