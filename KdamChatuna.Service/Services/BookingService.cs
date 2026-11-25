using KdamChatuna.Core.Common;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace KdamChatuna.Service.Services;


public class BookingService : IBookingService
{
    private readonly IRepository<ServiceSlot> _slots;
    private readonly IRepository<Appointment> _appointments;
    private readonly ILogger<BookingService> _logger;

    public BookingService(IRepository<ServiceSlot> slots,
                          IRepository<Appointment> appointments,
                          ILogger<BookingService> logger)
    {
        _slots = slots;
        _appointments = appointments;
        _logger = logger;
    }

    public async Task<Result<Appointment>> BookAsync(
        int slotId, int brideId, int brideTaskId, CancellationToken ct = default)
    {
        // FindAsync — עם מעקב אחרי הישות. EF חייב לזכור את ה-Version שנקרא,
        // אחרת לא יהיה לו ערך להשוות אליו בזמן ה-UPDATE
        var slot = await _slots.GetByIdAsync(slotId, ct);
        if (slot is null)
            return Result<Appointment>.NotFound("הסלוט לא נמצא");

        if (slot.Status != SlotStatus.Available)
            return Result<Appointment>.Conflict("הסלוט כבר נתפס על ידי כלה אחרת. נסי שוב.");

        if (slot.StartTimeUtc <= DateTime.UtcNow)
            return Result<Appointment>.BadRequest("לא ניתן לקבוע פגישה בזמן שעבר");

        var appointment = new Appointment
        {
            SlotId = slot.Id,
            BrideId = brideId,
            BrideTaskId = brideTaskId,
            CreatedAtUtc = DateTime.UtcNow
        };

        // העדכון הזה הוא מה שיוצר את ה-UPDATE עם תנאי ה-WHERE על Version
        slot.Status = SlotStatus.Booked;

        await _appointments.AddAsync(appointment, ct);

        try
        {
            // SaveChangesAsync ב-AppDbContext מחליף את slot.Version ל-Guid חדש,
            // ומשאיר את הערך הישן בתנאי ה-WHERE של ה-UPDATE
            await _slots.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _logger.LogWarning(
                "Concurrency conflict on ServiceSlot {SlotId} by bride {BrideId}",
                slotId, brideId);

            return Result<Appointment>.Conflict("הסלוט נתפס על ידי כלה אחרת. נסי שוב.");
        }

        return Result<Appointment>.Created(appointment);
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

        // מחיקה ולא עדכון סטטוס: לאינדקס הייחודי על SlotId אין מקום
        // לשנייה רשומה על אותו סלוט, ולכן רשומה מבוטלת הייתה חוסמת את הסלוט לנצח
        _appointments.Remove(appointment);

        await _slots.SaveChangesAsync(ct);

        return Result.NoContent();
    }
}