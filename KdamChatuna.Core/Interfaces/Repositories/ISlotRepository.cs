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

    /// <summary>
    /// סלוטים של בעלת מקצוע עם Appointment + Bride, בלי מעקב. null = כל הסלוטים של כל בעלות המקצוע.
    /// </summary>
    Task<List<ServiceSlot>> GetByVendorAsync(int? vendorId, DateTime? fromUtc, CancellationToken ct = default);

    /// <summary>כל הסלוטים של בעלת מקצוע מסוימת — בלי מעקב, לתצוגה/וולידציה.</summary>
    Task<List<ServiceSlot>> GetByVendorNoTrackingAsync(int vendorId, CancellationToken ct = default);

    /// <summary>בודק חפיפה בין סלוט קיים לסלוט מוצע — מרווח חצי־פתוח [start, end).</summary>
    Task<bool> HasOverlapAsync(
        int vendorId, DateTime startUtc, DateTime endUtc, int? excludeSlotId, CancellationToken ct = default);
}
