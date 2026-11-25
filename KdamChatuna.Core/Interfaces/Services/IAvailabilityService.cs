using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Availability;

namespace KdamChatuna.Core.Interfaces.Services;

public interface IAvailabilityService
{
    /// <summary>
    /// מחזיר את הסלוטים הפנויים שמתאימים למשימה: משך, תאריך יעד, חלק יום.
    /// הסינון מתבצע ב-SQL (לא בזיכרון) — סעיף 6 בקורס.
    /// </summary>
    Task<Result<List<AvailableSlotDto>>> GetAvailableAsync(
        int brideId,
        int taskId,
        DateOnly? dateFrom,
        DateOnly? dateTo,
        string? partOfDay,
        CancellationToken ct = default);
}
