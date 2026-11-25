using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KdamChatuna.Data.Repositories;

public class VendorRepository : Repository<Vendor>, IVendorRepository
{
    public VendorRepository(AppDbContext context) : base(context) { }

    public async Task<List<int>> GetIdsByOwnerAsync(int ownerMemberId, CancellationToken ct = default) =>
        await _set
            .AsNoTracking()
            .Where(v => v.OwnerMemberId == ownerMemberId)
            .Select(v => v.Id)
            .ToListAsync(ct);

    public async Task<(List<Vendor> Items, int Total)> GetPagedAsync(
        int? categoryId, int page, int pageSize, CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize is < 1 or > 50) pageSize = 10;

        var query = _set
            .AsNoTracking()
            .Include(v => v.Category)
            .Include(v => v.Tags)
            .AsQueryable();

        if (categoryId.HasValue)
            query = query.Where(v => v.CategoryId == categoryId.Value);

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderBy(v => v.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }
}
