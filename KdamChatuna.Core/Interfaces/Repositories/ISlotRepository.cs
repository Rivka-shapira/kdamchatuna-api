using KdamChatuna.Core.Entities;

namespace KdamChatuna.Core.Interfaces.Repositories;

public interface ISlotRepository : IRepository<ServiceSlot>
{
    /// <summary>סלוטים פנויים בטווח — Include(Vendor.Category), AsNoTracking, ממוין.</summary>
    Task<List<ServiceSlot>> GetAvailableSlotsAsync(
        DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);

    /// <summary>סלוט עם Vendor, בלי מעקב — לצפייה בלבד.</summary>
    Task<ServiceSlot?> GetWithVendorAsync(int slotId, CancellationToken ct = default);

    /// <summary>
    /// סלוט עם Vendor, <b>עם</b> מעקב — לשימוש בזרימת Book.
    /// EF חייב לעקוב אחרי השורה כדי שתהיה לו נקודת השוואה ל-Version.
    /// </summary>
    Task<ServiceSlot?> GetTrackedWithVendorAsync(int slotId, CancellationToken ct = default);
}
