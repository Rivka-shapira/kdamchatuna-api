using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs;
using KdamChatuna.Core.DTOs.Tasks;

namespace KdamChatuna.Core.Interfaces.Services;

public interface ITaskService
{
    Task<Result<PagedResult<TaskDto>>> GetPagedAsync(
        int brideId, string? status, int page, int pageSize, CancellationToken ct = default);

    Task<Result<TaskDto>> CreateAsync(
        CreateTaskRequest request, int brideId, CancellationToken ct = default);

    Task<Result<TaskDto>> UpdateStatusAsync(
        int taskId, int brideId, int newStatus, CancellationToken ct = default);

    /// <summary>
    /// לוח שנה וארכיון. statuses=null → הכל (הארכיון מבקש Completed).
    /// הרשימה הראשית משאירה את Completed מחוץ — לא מוחקים, מארכיונים.
    /// </summary>
    Task<Result<List<CalendarTaskDto>>> GetCalendarAsync(
        int brideId, DateOnly? from, DateOnly? to, string? statuses, CancellationToken ct = default);

    /// <summary>
    /// השעות התפוסות ביום — משימות פתוחות (כולל השעות שהמשך שלהן תופס)
    /// ופגישות שנקבעו. השרת הוא מקור האמת; הלקוח רק משלים תצוגה.
    /// </summary>
    Task<Result<List<BusyHourDto>>> GetBusyHoursAsync(
        int brideId, DateOnly date, CancellationToken ct = default);
}