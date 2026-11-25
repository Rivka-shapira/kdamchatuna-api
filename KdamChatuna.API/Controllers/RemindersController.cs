using System.Security.Claims;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KdamChatuna.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Bride")]
public class RemindersController : ControllerBase
{
    private readonly IRepository<Reminder> _reminders;

    public RemindersController(IRepository<Reminder> reminders) => _reminders = reminders;

    [HttpGet("upcoming")]
    public async Task<IActionResult> Upcoming(CancellationToken ct)
    {
        var brideId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var until = DateTime.UtcNow.AddDays(30);

        var list = await _reminders.ListAsync(
            r => r.BrideId == brideId && r.IsActive && r.RemindAtUtc <= until, ct);

        return Ok(list
            .OrderBy(r => r.RemindAtUtc)
            .Select(r => new
            {
                r.Id,
                r.Message,
                r.RemindAtUtc,
                r.IsActive
            }));
    }

    public record CreateReminderRequest(int? TaskId, string Message, DateTime RemindAtUtc);

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] CreateReminderRequest request, CancellationToken ct)
    {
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

        return Created($"/api/reminders/{reminder.Id}", new
        {
            reminder.Id,
            reminder.Message,
            reminder.RemindAtUtc,
            reminder.IsActive
        });
    }
}