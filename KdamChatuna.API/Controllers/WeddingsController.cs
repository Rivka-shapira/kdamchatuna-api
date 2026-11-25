using System.Security.Claims;
using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Wedding;
using KdamChatuna.Core.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KdamChatuna.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Bride")]
[Produces("application/json")]
public class WeddingsController : ControllerBase
{
    private readonly IWeddingService _weddings;

    public WeddingsController(IWeddingService weddings) => _weddings = weddings;

    private int BrideId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>תאריכי החתונה של הכלה המחוברת, כולל ספירת הימים והתקדמות.</summary>
    [HttpGet("mine")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMine(CancellationToken ct)
    {
        var result = await _weddings.GetForBrideAsync(BrideId, ct);

        return result.Status switch
        {
            ResultStatus.Ok => Ok(result.Value),
            ResultStatus.NotFound => NotFound(new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>עדכון תאריכי האירוסין והחתונה.</summary>
    [HttpPut("mine")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        [FromBody] UpdateWeddingRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { message = "הנתונים אינם תקינים", errors = ModelState });

        var result = await _weddings.UpdateAsync(BrideId, request, ct);

        return result.Status switch
        {
            ResultStatus.Ok => Ok(result.Value),
            ResultStatus.BadRequest => BadRequest(new { message = result.Error }),
            ResultStatus.NotFound => NotFound(new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }
}
