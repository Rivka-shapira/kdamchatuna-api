using KdamChatuna.Core.Entities;

namespace KdamChatuna.Core.Interfaces.Repositories;

public interface ITaskRepository : IRepository<BrideTask>
{
    Task<(List<BrideTask> Items, int Total)> GetPagedAsync(
        int brideId, string? status, int page, int pageSize, CancellationToken ct = default);
}