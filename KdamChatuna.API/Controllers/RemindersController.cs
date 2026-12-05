using System.Security.Claims;
using KdamChatuna.Core.DTOs.Reminders;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AutoMapper;

namespace KdamChatuna.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Bride")]
[Produces("application/json")]
public class RemindersController : ControllerBase
{
    private readonly IRepository<Reminder> _reminders;
    private readonly IMapper _mapper;

    public RemindersController(IRepository<Reminder> reminders, IMapper mapper)
    {
        _reminders = reminders;
        _mapper = mapper;
    }

    [HttpGet("upcoming")]
    [ProducesResponseType(typeof(IEnumerable<ReminderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Upcoming(CancellationToken ct)
    {
        var brideId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var now = DateTime.UtcNow;
        var until = now.AddDays(30);

        // חלון "קרובות" = מה-NOW ועד 30 יום. בלי התנאי התחתון (>= now)
        // תזכורות שכבר עברו היו מוצגות כ"קרובות". הכלת ה-NOW עצמו (>= ולא >)
        // שומרת על התנהגות העקבית עם POST, שדוחה רק RemindAtUtc <= UtcNow.
        var list = await _reminders.ListAsync(
            r => r.BrideId == brideId && r.IsActive && r.RemindAtUtc >= now && r.RemindAtUtc <= until, ct);

        var ordered = list.OrderBy(r => r.RemindAtUtc).ToList();
        return Ok(_mapper.Map<List<ReminderDto>>(ordered));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ReminderDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] CreateReminderRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { message = "הנתונים אינם תקינים", errors = ModelState });

        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { message = "יש להזין תוכן לתזכורת" });

        if (request.RemindAtUtc <= DateTime.UtcNow)
            return BadRequest(new { message = "מועד התזכורת חייב להיות בעתיד" });

        var brideId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        var reminder = new Reminder
        {
            BrideId = brideId,
            TaskId = request.TaskId,
            Message = request.Message.Trim(),
            RemindAtUtc = request.RemindAtUtc.ToUniversalTime(),
            IsActive = true
        };

        await _reminders.AddAsync(reminder, ct);
        await _reminders.SaveChangesAsync(ct);

        var dto = _mapper.Map<ReminderDto>(reminder);
        return Created($"/api/reminders/{reminder.Id}", dto);
    }
}
