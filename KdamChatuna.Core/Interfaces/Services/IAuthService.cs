using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Auth;

namespace KdamChatuna.Core.Interfaces.Services;

public interface IAuthService
{
    Task<Result<LoginResponse>> RegisterAsync(RegisterRequest req, CancellationToken ct = default);
    Task<Result<LoginResponse>> LoginAsync(LoginRequest req, CancellationToken ct = default);
}