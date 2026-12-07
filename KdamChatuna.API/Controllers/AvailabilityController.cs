using System.Security.Claims;
using KdamChatuna.Core.Common;
using KdamChatuna.Core.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KdamChatuna.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Bride")]
[Produces("application/json")]
public class AvailabilityController : ControllerBase
{
    private readonly IAvailabilityService _availability;

    public AvailabilityController(IAvailabilityService availability) => _availability = availability;

    private int BrideId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>
    /// חלונות פנויים שמתאימים למשימה: לפי משך, תאריך יעד, וחלק יום.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(
        [FromQuery] int taskId,
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? partOfDay,
        CancellationToken ct)
    {
        if (taskId <= 0)
            return BadRequest(new { message = "חובה לציין מזהה משימה" });

        var result = await _availability.GetAvailableAsync(BrideId, taskId, dateFrom, dateTo, partOfDay, ct);

        return result.Status switch
        {
            ResultStatus.Ok => Ok(result.Value),
            ResultStatus.BadRequest => BadRequest(new { message = result.Error }),
            ResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { message = result.Error }),
            ResultStatus.NotFound => NotFound(new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>
    /// GET /api/availability/day?date=YYYY-MM-DD — כל הסלוטים של אותו יום
    /// (פנוי/תפוס/חסום). משמש את לוח השנה להצגת "מה תפוס ומה פנוי".
    /// </summary>
    [HttpGet("day")]
    [ProducesResponseType(typeof(KdamChatuna.Core.DTOs.Availability.DayAvailabilityDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDay(
        [FromQuery] DateOnly date,
        CancellationToken ct)
    {
        if (date == default)
            return BadRequest(new { message = "חובה לציין תאריך" });

        var result = await _availability.GetDayAsync(date, ct);

        return result.Status switch
        {
            ResultStatus.Ok => Ok(result.Value),
            ResultStatus.BadRequest => BadRequest(new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }
}
