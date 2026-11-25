using KdamChatuna.Core.DTOs.Auth;
using KdamChatuna.Core.Interfaces.Services;
using Microsoft.AspNetCore.Mvc;

namespace KdamChatuna.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;

    public AuthController(IAuthService auth) => _auth = auth;

    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var result = await _auth.RegisterAsync(request, ct);

        return result.Status switch
        {
            Core.Common.ResultStatus.Created => StatusCode(StatusCodes.Status201Created, result.Value),
            Core.Common.ResultStatus.Conflict => Conflict(new { message = result.Error }),
            Core.Common.ResultStatus.BadRequest => BadRequest(new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    [HttpPost("login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var result = await _auth.LoginAsync(request, ct);

        return result.Status switch
        {
            Core.Common.ResultStatus.Ok => Ok(result.Value),
            Core.Common.ResultStatus.Unauthorized => Unauthorized(new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }
}