using AutoMapper;
using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Appointments;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Repositories;
using KdamChatuna.Core.Interfaces.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace KdamChatuna.Service.Services;

public class BookingService : IBookingService
{
    private readonly ISlotRepository _slots;
    private readonly IRepository<Appointment> _appointments;
    private readonly IRepository<BrideTask> _tasks;
    private readonly IRepository<Wedding> _weddings;
    private readonly IMapper _mapper;
    private readonly ILogger<BookingService> _logger;

    public BookingService(
        ISlotRepository slots,
        IRepository<Appointment> appointments,
        IRepository<BrideTask> tasks,
        IRepository<Wedding> weddings,
        IMapper mapper,
        ILogger<BookingService> logger)
    {
        _slots = slots;
        _appointments = appointments;
        _tasks = tasks;
        _weddings = weddings;
        _mapper = mapper;
        _logger = logger;
    }

    public async Task<Result<AppointmentDto>> BookAsync(
        int slotId, int brideId, int brideTaskId, CancellationToken ct = default)
    {
        // ----- ולידציה עסקית -----
        var wedding = await _weddings.FirstOrDefaultAsync(w => w.BrideId == brideId, ct);
        if (wedding is null)
            return Result<AppointmentDto>.NotFound("לא נמצאה חתונה למשתמשת");

        var task = await _tasks.FirstOrDefaultAsync(t => t.Id == brideTaskId, ct);
        if (task is null)
            return Result<AppointmentDto>.NotFound("המשימה לא נמצאה");
        if (task.WeddingId != wedding.Id)
            return Result<AppointmentDto>.Forbidden("אין לך הרשאה לקבוע פגישה על משימה זו");

        // ----- קריאה עם מעקב אחרי הישות (בלי AsNoTracking) + Include(Vendor) -----
        // EF חייב לזכור את ה-Version שנקרא, אחרת אין לו ערך להשוות בזמן ה-UPDATE.
        var slot = await _slots.GetTrackedWithVendorAsync(slotId, ct);
        if (slot is null)
            return Result<AppointmentDto>.NotFound("הסלוט לא נמצא");

        if (slot.Status != SlotStatus.Available)
            return Result<AppointmentDto>.Conflict("הסלוט כבר נתפס על ידי כלה אחרת. נסי שוב.");

        if (slot.StartTimeUtc <= DateTime.UtcNow)
            return Result<AppointmentDto>.BadRequest("לא ניתן לקבוע פגישה בזמן שעבר");

        var appointment = new Appointment
        {
            SlotId = slot.Id,
            BrideId = brideId,
            BrideTaskId = brideTaskId,
            CreatedAtUtc = DateTime.UtcNow
        };

        // עדכון הסטטוס — זה יוצר UPDATE ... WHERE Version = <old>
        slot.Status = SlotStatus.Booked;
        await _appointments.AddAsync(appointment, ct);

        try
        {
            await _slots.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _logger.LogWarning(
                "Concurrency conflict on ServiceSlot {SlotId} by bride {BrideId}",
                slotId, brideId);

            return Result<AppointmentDto>.Conflict("הסלוט נתפס על ידי כלה אחרת. נסי שוב.");
        }

        // ----- מיפוי ל-DTO (סעיף 8). ה-Slot כבר טעון עם Vendor — אין קריאה נוספת -----
        appointment.Slot = slot;
        return Result<AppointmentDto>.Created(_mapper.Map<AppointmentDto>(appointment));
    }

    public async Task<Result> CancelAsync(
        int appointmentId, int requesterId, bool isAdmin, CancellationToken ct = default)
    {
        var appointment = await _appointments.GetByIdAsync(appointmentId, ct);
        if (appointment is null)
            return Result.NotFound("הפגישה לא נמצאה");

        if (!isAdmin && appointment.BrideId != requesterId)
            return Result.Forbidden("אין לך הרשאה לבטל פגישה זו");

        var slot = await _slots.GetByIdAsync(appointment.SlotId, ct);
        if (slot is not null)
            slot.Status = SlotStatus.Available;

        // מחיקה ולא עדכון סטטוס: לאינדקס הייחודי על SlotId אין מקום לשנייה רשומה על אותו סלוט
        _appointments.Remove(appointment);

        await _slots.SaveChangesAsync(ct);

        return Result.NoContent();
    }

    /// <summary>
    /// הפגישות של הכלה, ממוין לפי מועד התחלה. הטווח מוחל על StartTimeUtc של הסלוט.
    /// הסינון לפי טווח מתבצע בזיכרון כי הוא נוגע ל-Slot.StartTimeUtc ולא לעמודת
    /// Appointment — כמות הפגישות של כלה אחת קטנה, ולכן אין כאן בעיית ביצועים.
    /// </summary>
    public async Task<Result<List<AppointmentDto>>> GetMineAsync(
        int brideId, DateTime? fromUtc, DateTime? toUtc, CancellationToken ct = default)
    {
        var owned = await _appointments.ListAsync(a => a.BrideId == brideId, ct);

        // שליפת הסלוטים הרלוונטיים בקריאה אחת
        var slotIds = owned.Select(a => a.SlotId).Distinct().ToList();
        if (slotIds.Count == 0)
            return Result<List<AppointmentDto>>.Ok(new List<AppointmentDto>());

        var slots = new List<ServiceSlot>(slotIds.Count);
        foreach (var id in slotIds)
        {
            var s = await _slots.GetWithVendorAsync(id, ct);
            if (s is not null) slots.Add(s);
        }
        var byId = slots.ToDictionary(s => s.Id);

        var list = owned
            .Where(a => byId.ContainsKey(a.SlotId))
            .Select(a => (Appointment: a, Slot: byId[a.SlotId]))
            .Where(x => fromUtc is null || x.Slot.StartTimeUtc >= fromUtc.Value)
            .Where(x => toUtc is null || x.Slot.StartTimeUtc <= toUtc.Value)
            .OrderBy(x => x.Slot.StartTimeUtc)
            .Select(x => new AppointmentDto
            {
                Id = x.Appointment.Id,
                SlotId = x.Appointment.SlotId,
                BrideId = x.Appointment.BrideId,
                BrideTaskId = x.Appointment.BrideTaskId,
                CreatedAtUtc = x.Appointment.CreatedAtUtc,
                StartTimeUtc = x.Slot.StartTimeUtc,
                EndTimeUtc = x.Slot.EndTimeUtc,
                VendorName = x.Slot.Vendor?.Name ?? string.Empty
            })
            .ToList();

        return Result<List<AppointmentDto>>.Ok(list);
    }
}
