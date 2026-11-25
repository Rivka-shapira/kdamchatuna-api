namespace KdamChatuna.Core.DTOs.Reminders;

public class ReminderDto
{
    public int Id { get; set; }
    public int? TaskId { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTime RemindAtUtc { get; set; }
    public bool IsActive { get; set; }
}
