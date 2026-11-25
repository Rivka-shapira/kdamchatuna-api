using System.Security.Claims;
using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Slots;
using KdamChatuna.Core.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KdamChatuna.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Vendor,Admin")]
[Produces("application/json")]
public class SlotsController : ControllerBase
{
    private readonly ISlotService _slots;

    public SlotsController(ISlotService slots) => _slots = slots;

    private int CurrentMemberId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string CurrentRole => User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

    /// <summary>
    /// GET /api/slots?vendorId=&amp;from=
    /// Vendor מקבל רק את הסלוטים שלו; Admin יכול לסנן לפי vendorId או לקבל הכל.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(List<SlotDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? vendorId,
        [FromQuery] DateTime? from,
        CancellationToken ct)
    {
        var result = await _slots.ListAsync(CurrentMemberId, CurrentRole, vendorId, from, ct);

        return result.Status switch
        {
            ResultStatus.Ok => Ok(result.Value),
            ResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    [HttpPost]
    [ProducesResponseType(typeof(SlotDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateSlotRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { message = "הנתונים אינם תקינים", errors = ModelState });

        var result = await _slots.CreateAsync(CurrentMemberId, CurrentRole, request, ct);

        return result.Status switch
        {
            ResultStatus.Created => Created($"/api/slots/{result.Value!.Id}", result.Value),
            ResultStatus.BadRequest => BadRequest(new { message = result.Error }),
            ResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { message = result.Error }),
            ResultStatus.NotFound => NotFound(new { message = result.Error }),
            ResultStatus.Conflict => Conflict(new { message = result.Error, code = "SLOT_OVERLAP" }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>POST /api/slots/block-day — חסימת יום שלם (חופשה/חג).</summary>
    [HttpPost("block-day")]
    [ProducesResponseType(typeof(SlotDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> BlockDay([FromBody] BlockDayRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { message = "הנתונים אינם תקינים", errors = ModelState });

        var result = await _slots.BlockDayAsync(CurrentMemberId, CurrentRole, request, ct);

        return result.Status switch
        {
            ResultStatus.Created => Created($"/api/slots/{result.Value!.Id}", result.Value),
            ResultStatus.Ok => Ok(result.Value),
            ResultStatus.BadRequest => BadRequest(new { message = result.Error }),
            ResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { message = result.Error }),
            ResultStatus.Conflict => Conflict(new { message = result.Error, code = "DAY_HAS_BOOKINGS" }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>POST /api/slots/{id}/unblock — שחרור יום חסום.</summary>
    [HttpPost("{id:int}/unblock")]
    [ProducesResponseType(typeof(SlotDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Unblock(int id, CancellationToken ct)
    {
        var result = await _slots.UnblockAsync(id, CurrentMemberId, CurrentRole, ct);

        return result.Status switch
        {
            ResultStatus.Ok => Ok(result.Value),
            ResultStatus.BadRequest => BadRequest(new { message = result.Error }),
            ResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { message = result.Error }),
            ResultStatus.NotFound => NotFound(new { message = result.Error }),
            ResultStatus.Conflict => Conflict(new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var result = await _slots.DeleteAsync(id, CurrentMemberId, CurrentRole, ct);

        return result.Status switch
        {
            ResultStatus.NoContent => NoContent(),
            ResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { message = result.Error }),
            ResultStatus.NotFound => NotFound(new { message = result.Error }),
            ResultStatus.Conflict => Conflict(new { message = result.Error, code = "SLOT_BOOKED" }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }
}
