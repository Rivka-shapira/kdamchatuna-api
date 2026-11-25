using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Slots;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Repositories;
using KdamChatuna.Core.Interfaces.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace KdamChatuna.Service.Services;

/// <summary>
/// ניהול סלוטים של בעלת מקצוע. כל חישוב שעון ישראל מרוכז ב-<see cref="IsraelTime"/>.
/// </summary>
public class SlotService : ISlotService
{
    private const string RoleVendor = "Vendor";
    private const string RoleAdmin = "Admin";
    private const int MinSlotMinutes = 30;
    private const int MaxSlotHours = 12;

    private readonly ISlotRepository _slots;
    private readonly IVendorRepository _vendors;
    private readonly ILogger<SlotService> _logger;

    public SlotService(ISlotRepository slots, IVendorRepository vendors, ILogger<SlotService> logger)
    {
        _slots = slots;
        _vendors = vendors;
        _logger = logger;
    }

    public async Task<Result<List<SlotDto>>> ListAsync(
        int requesterId, string requesterRole, int? vendorIdFilter, DateTime? fromUtc,
        CancellationToken ct = default)
    {
        var scopeVendorIds = await ResolveScopeVendorIdsAsync(
            requesterId, requesterRole, vendorIdFilter, ct);
        if (scopeVendorIds.Error is not null)
            return scopeVendorIds.Error;

        var ids = scopeVendorIds.Ids;
        if (ids is not null && ids.Count == 0)
            return Result<List<SlotDto>>.Ok(new List<SlotDto>());

        var slots = await _slots.GetByVendorAsync(
            ids is { Count: 1 } ? ids[0] : null, fromUtc, ct);

        var visible = ids is null
            ? slots
            : slots.Where(s => ids.Contains(s.VendorId)).ToList();

        return Result<List<SlotDto>>.Ok(visible.Select(Map).ToList());
    }

    public async Task<Result<SlotDto>> CreateAsync(
        int requesterId, string requesterRole, CreateSlotRequest request, CancellationToken ct = default)
    {
        var (vendorId, err) = await ResolveTargetVendorAsync(requesterId, requesterRole, request.VendorId, ct);
        if (err is not null) return err;

        var startUtc = NormalizeToUtc(request.StartTimeUtc);
        var endUtc = NormalizeToUtc(request.EndTimeUtc);

        if (endUtc <= startUtc)
            return Result<SlotDto>.BadRequest("שעת הסיום חייבת להיות אחרי שעת ההתחלה");

        var duration = endUtc - startUtc;
        if (duration < TimeSpan.FromMinutes(MinSlotMinutes))
            return Result<SlotDto>.BadRequest($"סלוט חייב להיות באורך {MinSlotMinutes} דקות לפחות");
        if (duration > TimeSpan.FromHours(MaxSlotHours))
            return Result<SlotDto>.BadRequest($"סלוט מקסימלי {MaxSlotHours} שעות");

        if (startUtc <= DateTime.UtcNow)
            return Result<SlotDto>.BadRequest("לא ניתן לפתוח סלוט בזמן שעבר");

        if (await _slots.HasOverlapAsync(vendorId, startUtc, endUtc, excludeSlotId: null, ct))
            return Result<SlotDto>.Conflict("קיים כבר סלוט חופף באותו זמן");

        var slot = new ServiceSlot
        {
            VendorId = vendorId,
            StartTimeUtc = startUtc,
            EndTimeUtc = endUtc,
            Status = SlotStatus.Available,
            Version = Guid.NewGuid()
        };

        await _slots.AddAsync(slot, ct);
        await _slots.SaveChangesAsync(ct);

        var vendor = await _vendors.GetByIdAsync(vendorId, ct);
        slot.Vendor = vendor!;
        _logger.LogInformation("Slot {SlotId} created by vendor {VendorId}", slot.Id, vendorId);

        return Result<SlotDto>.Created(Map(slot));
    }

    public async Task<Result<SlotDto>> BlockDayAsync(
        int requesterId, string requesterRole, BlockDayRequest request, CancellationToken ct = default)
    {
        var (vendorId, err) = await ResolveTargetVendorAsync(requesterId, requesterRole, request.VendorId, ct);
        if (err is not null) return err;

        var dayStart = IsraelTime.StartOfDayUtc(request.Date);
        var dayEnd = IsraelTime.EndOfDayUtc(request.Date);

        if (dayStart <= DateTime.UtcNow)
            return Result<SlotDto>.BadRequest("לא ניתן לחסום יום שכבר עבר");

        // אידמפוטנטי: סלוט חסום קיים שכבר מכסה את כל היום → מחזירים אותו.
        // השוואת חפיפה (לא הכלה מדויקת) — עמידה בדיוק שונה של המסד (µs מול ticks).
        var existing = await _slots.GetByVendorNoTrackingAsync(vendorId, ct);
        var daySpanMinutes = (dayEnd - dayStart).TotalMinutes;
        var alreadyBlocked = existing.FirstOrDefault(s =>
            s.Status == SlotStatus.Blocked
            && s.StartTimeUtc <= dayStart
            && (s.EndTimeUtc - dayStart).TotalMinutes >= daySpanMinutes - 1);
        if (alreadyBlocked is not null)
        {
            // האובייקט מגיע משאילתת NoTracking בלי Vendor — טוענים אותו כדי שה-DTO יהיה שלם
            var full = await _slots.GetWithVendorAsync(alreadyBlocked.Id, ct) ?? alreadyBlocked;
            return Result<SlotDto>.Ok(Map(full));
        }

        // סלוטים פנויים בטווח — הם ייבלעו בחסימה, לכן מוחקים אותם כדי שלא יופיעו לכלות
        var sameDay = existing
            .Where(s => s.StartTimeUtc < dayEnd && dayStart < s.EndTimeUtc)
            .ToList();

        if (sameDay.Any(s => s.Status == SlotStatus.Booked))
            return Result<SlotDto>.Conflict("יש פגישות קבועות ביום זה. יש לבטל אותן קודם.");

        foreach (var s in sameDay)
        {
            var tracked = await _slots.GetByIdAsync(s.Id, ct);
            if (tracked is not null) _slots.Remove(tracked);
        }

        var block = new ServiceSlot
        {
            VendorId = vendorId,
            StartTimeUtc = dayStart,
            EndTimeUtc = dayEnd,
            Status = SlotStatus.Blocked,
            Version = Guid.NewGuid()
        };
        await _slots.AddAsync(block, ct);
        await _slots.SaveChangesAsync(ct);

        var vendor = await _vendors.GetByIdAsync(vendorId, ct);
        block.Vendor = vendor!;
        _logger.LogInformation("Day blocked: vendor {VendorId}, date {Date}", vendorId, request.Date);

        return Result<SlotDto>.Created(Map(block));
    }

    public async Task<Result> DeleteAsync(
        int slotId, int requesterId, string requesterRole, CancellationToken ct = default)
    {
        var slot = await _slots.GetByIdAsync(slotId, ct);
        if (slot is null)
            return Result.NotFound("הסלוט לא נמצא");

        if (!await CanManageAsync(requesterId, requesterRole, slot.VendorId, ct))
            return Result.Forbidden("אין הרשאה למחוק סלוט זה");

        if (slot.Status == SlotStatus.Booked)
            return Result.Conflict("הסלוט תפוס. יש לבטל את הפגישה קודם דרך רשימת הפגישות.");

        _slots.Remove(slot);
        await _slots.SaveChangesAsync(ct);
        _logger.LogInformation("Slot {SlotId} deleted by member {RequesterId}", slotId, requesterId);
        return Result.NoContent();
    }

    public async Task<Result<SlotDto>> UnblockAsync(
        int slotId, int requesterId, string requesterRole, CancellationToken ct = default)
    {
        var slot = await _slots.GetTrackedWithVendorAsync(slotId, ct);
        if (slot is null)
            return Result<SlotDto>.NotFound("הסלוט לא נמצא");

        if (!await CanManageAsync(requesterId, requesterRole, slot.VendorId, ct))
            return Result<SlotDto>.Forbidden("אין הרשאה לשנות סלוט זה");

        if (slot.Status != SlotStatus.Blocked)
            return Result<SlotDto>.BadRequest("רק סלוט חסום ניתן לשחרור");

        slot.Status = SlotStatus.Available;
        try
        {
            await _slots.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result<SlotDto>.Conflict("הסלוט שונה במקביל. רענני ונסי שוב.");
        }

        return Result<SlotDto>.Ok(Map(slot));
    }

    // ----- עזר -----

    private async Task<(int VendorId, Result<SlotDto>? Error)> ResolveTargetVendorAsync(
        int requesterId, string requesterRole, int? requestedVendorId, CancellationToken ct)
    {
        var ownedIds = await ResolveOwnedVendorIdsAsync(requesterId, ct);

        if (requesterRole == RoleAdmin)
        {
            var target = requestedVendorId ?? ownedIds.FirstOrDefault();
            if (target == 0)
                return (0, Result<SlotDto>.BadRequest("Admin חייב לציין vendorId"));

            var v = await _vendors.GetByIdAsync(target, ct);
            if (v is null) return (0, Result<SlotDto>.NotFound("בעלת המקצוע לא נמצאה"));
            return (target, null);
        }

        if (requesterRole != RoleVendor)
            return (0, Result<SlotDto>.Forbidden("רק בעלת מקצוע או מנהל יכולים לנהל סלוטים"));

        if (ownedIds.Count == 0)
            return (0, Result<SlotDto>.Forbidden("למשתמש זה אין בעלת מקצוע משויכת"));

        int targetId;
        if (requestedVendorId.HasValue)
        {
            if (!ownedIds.Contains(requestedVendorId.Value))
                return (0, Result<SlotDto>.Forbidden("אין הרשאה לנהל סלוטים של בעלת מקצוע זו"));
            targetId = requestedVendorId.Value;
        }
        else if (ownedIds.Count == 1)
            targetId = ownedIds[0];
        else
            return (0, Result<SlotDto>.BadRequest("יש לציין vendorId — למשתמש יש כמה בעלות מקצוע"));

        return (targetId, null);
    }

    private async Task<bool> CanManageAsync(
        int requesterId, string requesterRole, int vendorId, CancellationToken ct)
    {
        if (requesterRole == RoleAdmin) return true;
        if (requesterRole != RoleVendor) return false;
        var owned = await ResolveOwnedVendorIdsAsync(requesterId, ct);
        return owned.Contains(vendorId);
    }

    /// <summary>
    /// מחזיר אילו Vendor IDs מותר למשתמש לראות. null = הכל (Admin בלי סינון).
    /// Vendor מקבל אך ורק את שלו — vendorIdFilter מתעלמים ממנו.
    /// </summary>
    private async Task<(List<int>? Ids, Result<List<SlotDto>>? Error)> ResolveScopeVendorIdsAsync(
        int requesterId, string requesterRole, int? vendorIdFilter, CancellationToken ct)
    {
        if (requesterRole == RoleAdmin)
            return (vendorIdFilter.HasValue ? new List<int> { vendorIdFilter.Value } : null, null);

        if (requesterRole == RoleVendor)
            return (await ResolveOwnedVendorIdsAsync(requesterId, ct), null);

        return (null, Result<List<SlotDto>>.Forbidden("אין הרשאה לצפות בסלוטים"));
    }

    private Task<List<int>> ResolveOwnedVendorIdsAsync(int ownerMemberId, CancellationToken ct) =>
        _vendors.GetIdsByOwnerAsync(ownerMemberId, ct);

    /// <summary>מקבל UTC (Kind=Utc) או שעה מקומית (Kind=Unspecified → שעון ישראל) ומחזיר UTC.</summary>
    private static DateTime NormalizeToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => IsraelTime.FromIsraelLocal(value)
    };

    private static SlotDto Map(ServiceSlot s) => new()
    {
        Id = s.Id,
        VendorId = s.VendorId,
        StartTimeUtc = s.StartTimeUtc,
        EndTimeUtc = s.EndTimeUtc,
        Status = s.Status.ToString(),
        DurationHours = Math.Round((s.EndTimeUtc - s.StartTimeUtc).TotalHours, 2),
        BookedByBrideName = s.Appointment?.Bride?.FullName,
        AppointmentId = s.Appointment?.Id
    };
}
