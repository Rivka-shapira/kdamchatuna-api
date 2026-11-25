using KdamChatuna.Core.Entities;

namespace KdamChatuna.Core.Interfaces.Repositories;

public interface IVendorRepository : IRepository<Vendor>
{
    /// <summary>
    /// Pagination אמיתי: Skip/Take בתוך השאילתה, Include(Category + Tags) בשאילתה אחת.
    /// </summary>
    Task<(List<Vendor> Items, int Total)> GetPagedAsync(
        int? categoryId, int page, int pageSize, CancellationToken ct = default);
}
