using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Availability;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Repositories;
using KdamChatuna.Core.Interfaces.Services;

namespace KdamChatuna.Service.Services;

public class AvailabilityService : IAvailabilityService
{
    private readonly ISlotRepository _slots;
    private readonly IRepository<Core.Entities.Wedding> _weddings;
    private readonly IRepository<Core.Entities.BrideTask> _tasks;

    public AvailabilityService(
        ISlotRepository slots,
        IRepository<Core.Entities.Wedding> weddings,
        IRepository<Core.Entities.BrideTask> tasks)
    {
        _slots = slots;
        _weddings = weddings;
        _tasks = tasks;
    }

    public async Task<Result<List<AvailableSlotDto>>> GetAvailableAsync(
        int brideId,
        int taskId,
        DateOnly? dateFrom,
        DateOnly? dateTo,
        string? partOfDay,
        CancellationToken ct = default)
    {
        // 1. המשימה חייבת להיות של הכלה. אחרת — 403, לא 404, כדי לא לחשוף קיום.
        var wedding = await _weddings.FirstOrDefaultAsync(w => w.BrideId == brideId, ct);
        if (wedding is null)
            return Result<List<AvailableSlotDto>>.NotFound("לא נמצאה חתונה למשתמשת");

        var task = await _tasks.FirstOrDefaultAsync(t => t.Id == taskId, ct);
        if (task is null)
            return Result<List<AvailableSlotDto>>.NotFound("המשימה לא נמצאה");
        if (task.WeddingId != wedding.Id)
            return Result<List<AvailableSlotDto>>.Forbidden("אין לך הרשאה לצפות בזמינות למשימה זו");

        // 2. חלון התאריכים: ברירת מחדל — מהרגע הנוכחי ועד תאריך היעד של המשימה.
        var now = DateTime.UtcNow;
        var fromUtc = dateFrom.HasValue
            ? new DateTime(dateFrom.Value.Year, dateFrom.Value.Month, dateFrom.Value.Day, 0, 0, 0, DateTimeKind.Utc)
            : now;
        if (fromUtc < now) fromUtc = now;

        var taskDueUtc = new DateTime(task.DueDate.Year, task.DueDate.Month, task.DueDate.Day, 23, 59, 59, DateTimeKind.Utc);
        var toUtc = dateTo.HasValue
            ? new DateTime(dateTo.Value.Year, dateTo.Value.Month, dateTo.Value.Day, 23, 59, 59, DateTimeKind.Utc)
            : taskDueUtc;
        if (toUtc > taskDueUtc) toUtc = taskDueUtc;
        if (toUtc < fromUtc)
            return Result<List<AvailableSlotDto>>.Ok(new List<AvailableSlotDto>());

        // 3. סינון בסיסי ב-SQL: פנוי, בטווח התאריכים, ומספיק ארוך.
        var slots = await _slots.GetAvailableSlotsAsync(fromUtc, toUtc, ct);

        var needed = TimeSpan.FromHours(task.EstimatedHours);
        var filtered = slots
            .Where(s => (s.EndTimeUtc - s.StartTimeUtc) >= needed)
            .Where(s => partOfDay is null
                        || (Enum.TryParse<PartOfDay>(partOfDay, true, out var pod) && partOfDay is not null
                            && PodOf(s.StartTimeUtc) == pod))
            .ToList();

        var dto = filtered.Select(s => new AvailableSlotDto
        {
            SlotId = s.Id,
            VendorId = s.VendorId,
            VendorName = s.Vendor?.Name ?? string.Empty,
            VendorPhone = s.Vendor?.Phone,
            CategoryName = s.Vendor?.Category?.Name ?? string.Empty,
            StartTimeUtc = s.StartTimeUtc,
            EndTimeUtc = s.EndTimeUtc,
            DurationHours = (s.EndTimeUtc - s.StartTimeUtc).TotalHours
        }).ToList();

        return Result<List<AvailableSlotDto>>.Ok(dto);
    }

    /// <summary>
    /// חלק היום לפי שעון ישראל. היסט של +2/+3 שעות — כאן UTC מה-API,
    /// ובפועל התצוגה ללקוח מקומית. מיפוי כללי:
    /// 05–11 בוקר, 11–14 צהריים, 14–18 אחר הצהריים, 18–23 ערב.
    /// </summary>
    private static PartOfDay PodOf(DateTime startUtc)
    {
        var localHour = startUtc.AddHours(2).Hour; // +2 כמקורב ישראל
        return localHour switch
        {
            >= 5 and < 11 => PartOfDay.Morning,
            >= 11 and < 14 => PartOfDay.Noon,
            >= 14 and < 18 => PartOfDay.Afternoon,
            _ => PartOfDay.Evening
        };
    }
}
