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
}
