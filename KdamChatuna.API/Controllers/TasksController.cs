using System.Security.Claims;
using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Tasks;
using KdamChatuna.Core.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KdamChatuna.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Bride")]
public class TasksController : ControllerBase
{
    private readonly ITaskService _tasks;

    public TasksController(ITaskService tasks) => _tasks = tasks;

    private int BrideId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        var result = await _tasks.GetPagedAsync(BrideId, status, page, pageSize, ct);

        return result.Status switch
        {
            ResultStatus.Ok => Ok(result.Value),
            ResultStatus.NotFound => NotFound(new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateTaskRequest request, CancellationToken ct)
    {
        var result = await _tasks.CreateAsync(request, BrideId, ct);

        return result.Status switch
        {
            ResultStatus.Ok => Created($"/api/tasks/{result.Value!.Id}", result.Value),
            ResultStatus.BadRequest => BadRequest(new { message = result.Error }),
            // 409 — לא "נתונים לא תקינים" כללי, אלא קונפליקט אמיתי שהמשתמשת
            // יכולה לפתור: השעה כבר תפוסה. הלקוח מציג את ההודעה كما היא.
            ResultStatus.Conflict => Conflict(new { message = result.Error }),
            ResultStatus.NotFound => NotFound(new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>
    /// השעות התפוסות ביום — לטופס המשימה. 200 עם רשימה (אפשר גם ריקה),
    /// 400 אם לא נשלח תאריך, 404 אם אין למי להחזיר.
    /// </summary>
    [HttpGet("busy-hours")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetBusyHours([FromQuery] DateOnly date, CancellationToken ct)
    {
        if (date == default)
            return BadRequest(new { message = "חובה לציין תאריך" });

        var result = await _tasks.GetBusyHoursAsync(BrideId, date, ct);

        return result.Status switch
        {
            ResultStatus.Ok => Ok(result.Value),
            ResultStatus.BadRequest => BadRequest(new { message = result.Error }),
            ResultStatus.NotFound => NotFound(new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>
    /// GET /api/tasks/calendar?from=&amp;to=&amp;statuses=
    /// לוח שנה וארכיון. statuses חסר → כל הסטטוסים.
    /// ארכיון: statuses=Completed.
    /// </summary>
    [HttpGet("calendar")]
    [ProducesResponseType(typeof(List<CalendarTaskDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCalendar(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] string? statuses,
        CancellationToken ct)
    {
        if (from.HasValue && to.HasValue && to < from)
            return BadRequest(new { message = "תאריך הסיום חייב להיות אחרי תאריך ההתחלה" });

        var result = await _tasks.GetCalendarAsync(BrideId, from, to, statuses, ct);

        return result.Status switch
        {
            ResultStatus.Ok => Ok(result.Value),
            ResultStatus.NotFound => NotFound(new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateStatus(
        int id, [FromBody] UpdateTaskStatusRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { message = "הנתונים אינם תקינים", errors = ModelState });

        var result = await _tasks.UpdateStatusAsync(id, BrideId, request.Status, ct);

        return result.Status switch
        {
            ResultStatus.Ok => Ok(result.Value),
            ResultStatus.BadRequest => BadRequest(new { message = result.Error }),
            ResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { message = result.Error }),
            ResultStatus.NotFound => NotFound(new { message = result.Error }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }
}