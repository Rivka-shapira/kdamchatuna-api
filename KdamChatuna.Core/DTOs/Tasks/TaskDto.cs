namespace KdamChatuna.Core.DTOs.Tasks;

public class TaskDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public int EstimatedHours { get; set; }
    public DateOnly DueDate { get; set; }
    public string PreferredPartOfDay { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int? PreferredHour { get; set; }
}