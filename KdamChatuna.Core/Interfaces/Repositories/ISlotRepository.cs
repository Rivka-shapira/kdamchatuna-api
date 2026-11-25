using KdamChatuna.Core.Entities;

namespace KdamChatuna.Core.Interfaces.Repositories;

public interface ISlotRepository : IRepository<ServiceSlot>
{
    Task<List<ServiceSlot>> GetAvailableSlotsAsync(
        DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);

    Task<ServiceSlot?> GetWithVendorAsync(int slotId, CancellationToken ct = default);
}