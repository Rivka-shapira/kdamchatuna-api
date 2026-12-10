using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs;
using KdamChatuna.Core.DTOs.Tasks;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Repositories;
using KdamChatuna.Core.Interfaces.Services;
using TaskStatus = KdamChatuna.Core.Enums.TaskStatus;
namespace KdamChatuna.Service.Services;

public class TaskService : ITaskService
{
    private readonly ITaskRepository _tasks;
    private readonly IRepository<Wedding> _weddings;
    private readonly IRepository<Appointment> _appointments;
    private readonly ISlotRepository _slots;
    private readonly AutoMapper.IMapper _mapper;

    public TaskService(
        ITaskRepository tasks,
        IRepository<Wedding> weddings,
        IRepository<Appointment> appointments,
        ISlotRepository slots,
        AutoMapper.IMapper mapper)
    {
        _tasks = tasks;
        _weddings = weddings;
        _appointments = appointments;
        _slots = slots;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<TaskDto>>> GetPagedAsync(
        int brideId, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize is < 1 or > 50) pageSize = 10;

        var wedding = await _weddings.FirstOrDefaultAsync(w => w.BrideId == brideId, ct);
        if (wedding is null)
            return Result<PagedResult<TaskDto>>.NotFound("לא נמצאה חתונה למשתמשת");

        // Skip/Take מתבצעים בתוך השאילתה — לא בזיכרון.
        var (items, total) = await _tasks.GetPagedAsync(brideId, status, page, pageSize, ct);

        return Result<PagedResult<TaskDto>>.Ok(new PagedResult<TaskDto>
        {
            Items = _mapper.Map<List<TaskDto>>(items),
            TotalCount = total,
            Page = page,
            PageSize = pageSize
        });
    }
    
    public async Task<Result<TaskDto>> CreateAsync(
        CreateTaskRequest request, int brideId, CancellationToken ct = default)
    {
        var wedding = await _weddings.FirstOrDefaultAsync(w => w.BrideId == brideId, ct);
        if (wedding is null)
            return Result<TaskDto>.NotFound("לא נמצאה חתונה למשתמשת");

        if (request.DueDate > wedding.WeddingDate)
            return Result<TaskDto>.BadRequest("תאריך היעד חייב להיות לפני תאריך החתונה");

        // --- התנגשות שעות: שעה אחת, פעמיים — לא ---
        // שתי משימות באותו יום בלוח הזמנים אותה שעה (או חופפות במשך) אינן
        // אפשריות, וכך גם משימה על גבי פגישה שנקבעה. הבדיקה בשרת ולא רק
        // בטופס: לקוח אחר, טוקן אחר, או שני לשוניות — כולם עוברים כאן.
        if (request.PreferredHour is int wantedHour)
        {
            if (wantedHour is < 0 or > 23)
                return Result<TaskDto>.BadRequest("השעה חייבת להיות בין 00:00 ל-23:00");

            var busy = await GetBusyHoursCoreAsync(brideId, request.DueDate, ct);

            // כל שעה שהמשימה תופסת (משך המשימה) נבדקת מול השעות התפוסות.
            for (var h = wantedHour; h < wantedHour + Math.Max(1, request.EstimatedHours); h++)
            {
                var taken = busy.FirstOrDefault(b => b.Hour == h);
                if (taken is null) continue;

                var what = taken.Kind == "appointment" ? "פגישה" : "משימה";
                return Result<TaskDto>.Conflict(
                    $"ב־{h:00}:00 כבר יש {what} ביום זה ({taken.Label}). " +
                    "בחרי שעה אחרת.");
            }
        }

        var task = new BrideTask
        {
            PreferredHour = request.PreferredHour,
            WeddingId = wedding.Id,
            Title = request.Title.Trim(),
            EstimatedHours = request.EstimatedHours,
            DueDate = request.DueDate,
            PreferredPartOfDay = (PartOfDay)request.PreferredPartOfDay,
            Status = TaskStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };

        await _tasks.AddAsync(task, ct);
        await _tasks.SaveChangesAsync(ct);

        return Result<TaskDto>.Ok(_mapper.Map<TaskDto>(task));
    }

    public async Task<Result<TaskDto>> UpdateStatusAsync(
        int taskId, int brideId, int newStatus, CancellationToken ct = default)
    {
        var task = await _tasks.GetByIdAsync(taskId, ct);
        if (task is null)
            return Result<TaskDto>.NotFound("המשימה לא נמצאה");

        var wedding = await _weddings.FirstOrDefaultAsync(w => w.BrideId == brideId, ct);
        if (wedding is null || task.WeddingId != wedding.Id)
            return Result<TaskDto>.Forbidden("אין לך הרשאה לעדכן משימה זו");

        if (!Enum.IsDefined(typeof(TaskStatus), newStatus))
            return Result<TaskDto>.BadRequest("סטטוס לא חוקי");

        task.Status = (TaskStatus)newStatus;
        _tasks.Update(task);
        await _tasks.SaveChangesAsync(ct);

        return Result<TaskDto>.Ok(_mapper.Map<TaskDto>(task));
    }

    public async Task<Result<List<CalendarTaskDto>>> GetCalendarAsync(
        int brideId, DateOnly? from, DateOnly? to, string? statuses, CancellationToken ct = default)
    {
        var wedding = await _weddings.FirstOrDefaultAsync(w => w.BrideId == brideId, ct);
        if (wedding is null)
            return Result<List<CalendarTaskDto>>.NotFound("לא נמצאה חתונה למשתמשת");

        // "Pending,InProgress" → enum[]. ערך לא חוקי מתעלמים ממנו; אם אחרי הפרסור
        // לא נשאר כלום — חוזרים לכל הסטטוסים ולא מחזירים רשימה ריקה מטעה.
        List<TaskStatus>? parsed = null;
        if (!string.IsNullOrWhiteSpace(statuses))
        {
            parsed = new List<TaskStatus>();
            foreach (var token in statuses.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (Enum.TryParse<TaskStatus>(token, true, out var st))
                    parsed.Add(st);
            }

            if (parsed.Count == 0) parsed = null;
        }

        var items = await _tasks.GetForCalendarAsync(brideId, from, to, parsed, ct);

        // תאריך "היום" לפי שעון ישראל — לא UTC
        var today = IsraelTime.ToIsraelDate(DateTime.UtcNow);

        var dto = items.Select(t => new CalendarTaskDto
        {
            Id = t.Id,
            Title = t.Title,
            DueDate = t.DueDate,
            EstimatedHours = t.EstimatedHours,
            Status = t.Status.ToString(),
            PreferredPartOfDay = t.PreferredPartOfDay.ToString(),
            PreferredHour = t.PreferredHour,
            IsOverdue = t.Status != TaskStatus.Completed && t.DueDate < today
        }).ToList();

        return Result<List<CalendarTaskDto>>.Ok(dto);
    }

    /// <summary>השעות התפוסות ביום — לטופס לפני שהוא נשלח, ולבדיקה בעת השמירה.</summary>
    public async Task<Result<List<BusyHourDto>>> GetBusyHoursAsync(
        int brideId, DateOnly date, CancellationToken ct = default)
    {
        var wedding = await _weddings.FirstOrDefaultAsync(w => w.BrideId == brideId, ct);
        if (wedding is null)
            return Result<List<BusyHourDto>>.NotFound("לא נמצאה חתונה למשתמשת");

        var busy = await GetBusyHoursCoreAsync(brideId, date, ct);
        return Result<List<BusyHourDto>>.Ok(busy);
    }

    /// <summary>
    /// שעות תפוסות של יום: משימות שאינן מבוטלות (כל שעה שהמשך שלהן תופס,
    /// לא רק שעת ההתחלה) + פגישות שנקבעו. השעה מומרת לשעון ישראל.
    /// </summary>
    private async Task<List<BusyHourDto>> GetBusyHoursCoreAsync(
        int brideId, DateOnly date, CancellationToken ct)
    {
        var busy = new List<BusyHourDto>();

        var tasks = await _tasks.GetByDueDateAsync(brideId, date, ct);
        foreach (var t in tasks.Where(t => t.PreferredHour is not null))
        {
            var hours = new List<int>();
            for (var i = 0; i < Math.Max(1, Math.Min(t.EstimatedHours, 12)); i++)
                hours.Add(t.PreferredHour!.Value + i);

            foreach (var h in hours)
                busy.Add(new BusyHourDto { Hour = h, Kind = "task", Label = t.Title });
        }

        // פגישות — נקבעות לפי סלוט, ולכן השעה נגזרת מ-StartTimeUtc בשעון ישראל.
        // מחפשים טווח קצת רחב יותר מסביב ליום, כי יום ישראלי זז מול UTC.
        var fromUtc = IsraelTime.StartOfDayUtc(date).AddHours(-3);
        var toUtc = IsraelTime.EndOfDayUtc(date).AddHours(3);

        var appts = await _appointments.ListAsync(
            a => a.BrideId == brideId, ct);

        foreach (var appt in appts)
        {
            var slot = await _slots.GetWithVendorAsync(appt.SlotId, ct);
            if (slot is null) continue;
            if (slot.StartTimeUtc < fromUtc || slot.StartTimeUtc > toUtc) continue;
            if (IsraelTime.ToIsraelDate(slot.StartTimeUtc) != date) continue;

            var startHour = IsraelTime.ToIsraelHour(slot.StartTimeUtc);
            var endLocal = IsraelTime.ToIsraelLocal(slot.EndTimeUtc);
            var endHour = endLocal.Hour + (endLocal.Minute > 0 ? 1 : 0);

            for (var h = startHour; h < endHour; h++)
            {
                if (h is < 0 or > 23) continue;
                busy.Add(new BusyHourDto
                {
                    Hour = h,
                    Kind = "appointment",
                    Label = slot.Vendor?.Name ?? "פגישה"
                });
            }
        }

        return busy
            .GroupBy(b => b.Hour)
            .Select(g => g.First())          // שעה אחת = רשומה אחת
            .OrderBy(b => b.Hour)
            .ToList();
    }

    /// <summary>
    /// השעות שהמשימה תופסת: מהשעה שנבחרה עד סוף המשך שלה.
    /// מינימום שעה אחת — EstimatedHours מוגבל ל-1 ומעלה בטופס ובולידציה.
    /// </summary>
    private static IEnumerable<int> HoursOf(int estimatedHours, int? startHour = null)
    {
        var count = Math.Max(1, Math.Min(estimatedHours, 12));
        var start = startHour ?? 0;
        for (var i = 0; i < count; i++)
            yield return start + i;
    }
}