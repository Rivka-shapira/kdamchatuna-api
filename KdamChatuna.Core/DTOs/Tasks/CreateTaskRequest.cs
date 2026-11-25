using System.ComponentModel.DataAnnotations;

namespace KdamChatuna.Core.DTOs.Tasks;

public class CreateTaskRequest
{
    [Required, MinLength(2), MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Range(1, 24)]
    public int EstimatedHours { get; set; }

    [Required]
    public DateOnly DueDate { get; set; }

    [Range(1, 4)]
    public int PreferredPartOfDay { get; set; }
    [Range(0, 23)]
    public int? PreferredHour { get; set; }
}