using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Slots;

namespace KdamChatuna.Core.Interfaces.Services;

public interface ISlotService
{
    /// <summary>
    /// צפייה בסלוטים. Vendor רואה רק את שלו (vendorId מסונן בכוח),
    /// Admin רואה הכל. Status=Booked כולל שם הכלה שקבעה.
    /// </summary>
    Task<Result<List<SlotDto>>> ListAsync(
        int requesterId, string requesterRole, int? vendorIdFilter, DateTime? fromUtc,
        CancellationToken ct = default);

    /// <summary>פתיחת סלוט חדש. דוחה חפיפה עם סלוט קיים של אותה בעלת מקצוע.</summary>
    Task<Result<SlotDto>> CreateAsync(
        int requesterId, string requesterRole, CreateSlotRequest request, CancellationToken ct = default);

    /// <summary>חסימת יום שלם. אידמפוטנטי — חוזר על יום חסום → מחזיר את הקיים.</summary>
    Task<Result<SlotDto>> BlockDayAsync(
        int requesterId, string requesterRole, BlockDayRequest request, CancellationToken ct = default);

    /// <summary>ביטול/פתיחה מחדש של סלוט. סלוט תפוס (Booked) אינו ניתן לביטול — יש לבטל את הפגישה.</summary>
    Task<Result> DeleteAsync(
        int slotId, int requesterId, string requesterRole, CancellationToken ct = default);

    /// <summary>הפיכת סלוט חסום (Blocked) לפנוי (Available) — "שחרור" יום.</summary>
    Task<Result<SlotDto>> UnblockAsync(
        int slotId, int requesterId, string requesterRole, CancellationToken ct = default);
}
