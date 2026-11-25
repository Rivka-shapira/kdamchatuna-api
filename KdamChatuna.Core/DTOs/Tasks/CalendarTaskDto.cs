namespace KdamChatuna.Core.DTOs.Tasks;

/// <summary>משימה כפי שמופיעה בלוח השנה ובארכיון — קלה, בלי pagination.</summary>
public class CalendarTaskDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateOnly DueDate { get; set; }
    public int EstimatedHours { get; set; }
    public string Status { get; set; } = string.Empty;
    public string PreferredPartOfDay { get; set; } = string.Empty;
    public int? PreferredHour { get; set; }

    /// <summary>true כשהתאריך כבר עבר והמשימה עדיין לא הושלמה — מסומן באדום בלוח.</summary>
    public bool IsOverdue { get; set; }
}
