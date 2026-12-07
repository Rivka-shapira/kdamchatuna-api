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

    /// <summary>
    /// תמונת היום: כל הסלוטים של יום מסוים אצל כל בעלות המקצוע —
    /// פנויים, תפוסים וחסומים. משמש את לוח השנה כדי להראות לכלה
    /// "מה תפוס ומה פנוי" לפני שהיא מוסיפה משימה.
    /// מוצגים רק סלוטים של אותו יום (לפי שעון ישראל).
    /// </summary>
    Task<Result<DayAvailabilityDto>> GetDayAsync(
        DateOnly date,
        CancellationToken ct = default);
}
