namespace KdamChatuna.Core.DTOs.Reminders;

public class CreateReminderRequest
{
    public int? TaskId { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTime RemindAtUtc { get; set; }
}
