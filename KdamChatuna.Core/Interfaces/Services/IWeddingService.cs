using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Wedding;

namespace KdamChatuna.Core.Interfaces.Services;

public interface IWeddingService
{
    Task<Result<WeddingDto>> GetForBrideAsync(int brideId, CancellationToken ct = default);
    Task<Result<WeddingDto>> UpdateAsync(int brideId, UpdateWeddingRequest request, CancellationToken ct = default);
}
