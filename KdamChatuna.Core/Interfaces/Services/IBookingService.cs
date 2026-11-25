using KdamChatuna.Core.Common;
using KdamChatuna.Core.Entities;

namespace KdamChatuna.Core.Interfaces.Services;

public interface IBookingService
{
    Task<Result<Appointment>> BookAsync(int slotId, int brideId, int brideTaskId, CancellationToken ct = default);
    Task<Result> CancelAsync(int appointmentId, int requesterId, bool isAdmin, CancellationToken ct = default);
}