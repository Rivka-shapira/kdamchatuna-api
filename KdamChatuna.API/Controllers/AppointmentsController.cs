using System.Security.Claims;
using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Appointments;
using KdamChatuna.Core.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KdamChatuna.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Bride")]
[Produces("application/json")]
public class AppointmentsController : ControllerBase
{
    private readonly IBookingService _booking;

    public AppointmentsController(IBookingService booking) => _booking = booking;

    private int CurrentMemberId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsAdmin => User.IsInRole("Admin");

    /// <summary>
    /// GET /api/appointments?from=&amp;to= — הפגישות של הכלה המחוברת.
    /// from/to הם UTC אופציונליים; ללא פרמטרים מחזיר את כל הפגישות.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(List<AppointmentDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        CancellationToken ct)
    {
        var result = await _booking.GetMineAsync(CurrentMemberId, from, to, ct);

        return result.Status switch
        {
            ResultStatus.Ok => Ok(result.Value),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    [HttpPost]
    [ProducesResponseType(typeof(AppointmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Book(
        [FromBody] CreateAppointmentRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { message = "הנתונים אינם תקינים", errors = ModelState });

        var result = await _booking.BookAsync(request.SlotId, CurrentMemberId, request.BrideTaskId, ct);

        return result.Status switch
        {
            ResultStatus.Created => CreatedAtAction(
                actionName: nameof(Book),
                routeValues: new { id = result.Value!.Id },
                value: result.Value),
            ResultStatus.Conflict => Conflict(new
            {
                message = result.Error,
                code = "SLOT_TAKEN"
            }),
            ResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { message = result.Error }),
            ResultStatus.NotFound => NotFound(new { message = result.Error }),
            ResultStatus.BadRequest => BadRequest(new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        var result = await _booking.CancelAsync(id, CurrentMemberId, IsAdmin, ct);

        return result.Status switch
        {
            ResultStatus.NoContent => NoContent(),
            ResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { message = result.Error }),
            ResultStatus.NotFound => NotFound(new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }
}