using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KdamChatuna.Data.Repositories;

public class SlotRepository : Repository<ServiceSlot>, ISlotRepository
{
    public SlotRepository(AppDbContext context) : base(context) { }

    public async Task<List<ServiceSlot>> GetAvailableSlotsAsync(
        DateTime fromUtc, DateTime toUtc, CancellationToken ct = default)
    {
        return await _set
            .AsNoTracking()
            .Include(s => s.Vendor)
                .ThenInclude(v => v.Category)
            .Where(s => s.Status == SlotStatus.Available
                        && s.StartTimeUtc >= fromUtc
                        && s.StartTimeUtc <= toUtc)
            .OrderBy(s => s.StartTimeUtc)
            .ToListAsync(ct);
    }

    public async Task<ServiceSlot?> GetWithVendorAsync(int slotId, CancellationToken ct = default)
    {
        return await _set
            .AsNoTracking()
            .Include(s => s.Vendor)
                .ThenInclude(v => v.Category)
            .FirstOrDefaultAsync(s => s.Id == slotId, ct);
    }

    public async Task<ServiceSlot?> GetTrackedWithVendorAsync(int slotId, CancellationToken ct = default)
    {
        // בלי AsNoTracking — EF עוקב אחרי הרשומה כדי לזהות שינוי Version בזמן SaveChanges.
        return await _set
            .Include(s => s.Vendor)
                .ThenInclude(v => v.Category)
            .FirstOrDefaultAsync(s => s.Id == slotId, ct);
    }

    public async Task<List<ServiceSlot>> GetByVendorAsync(
        int? vendorId, DateTime? fromUtc, CancellationToken ct = default)
    {
        var query = _set
            .AsNoTracking()
            .Include(s => s.Vendor)
            .Include(s => s.Appointment)
                .ThenInclude(a => a!.Bride)
            .AsQueryable();

        if (vendorId.HasValue)
            query = query.Where(s => s.VendorId == vendorId.Value);

        if (fromUtc.HasValue)
            query = query.Where(s => s.EndTimeUtc >= fromUtc.Value);

        return await query
            .OrderBy(s => s.StartTimeUtc)
            .ToListAsync(ct);
    }

    public async Task<List<ServiceSlot>> GetByVendorNoTrackingAsync(int vendorId, CancellationToken ct = default)
    {
        return await _set
            .AsNoTracking()
            .Where(s => s.VendorId == vendorId)
            .OrderBy(s => s.StartTimeUtc)
            .ToListAsync(ct);
    }

    public async Task<bool> HasOverlapAsync(
        int vendorId, DateTime startUtc, DateTime endUtc, int? excludeSlotId, CancellationToken ct = default)
    {
        // חפיפה של קטעים חצי־פתוחים: aStart < bEnd && bStart < aEnd
        return await _set
            .AsNoTracking()
            .AnyAsync(s =>
                s.VendorId == vendorId
                && (!excludeSlotId.HasValue || s.Id != excludeSlotId.Value)
                && s.StartTimeUtc < endUtc
                && startUtc < s.EndTimeUtc, ct);
    }
}

