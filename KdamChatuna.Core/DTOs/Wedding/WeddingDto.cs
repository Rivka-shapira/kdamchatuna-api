namespace KdamChatuna.Core.DTOs.Wedding;

/// <summary>
/// תמונת מצב של החתונה עבור הכלה. הספירות מחושבות ב-Service (לא תמידי
/// לערך תאריך "היום" של השרת) כדי שהלקוח יקבל מספרים מוכנים להצגה.
/// </summary>
public class WeddingDto
{
    public int Id { get; set; }
    public DateOnly EngagementDate { get; set; }
    public DateOnly WeddingDate { get; set; }

    /// <summary>ימים שנותרו עד החתונה. 0 ביום החתונה עצמו, שלילי אחרי.</summary>
    public int DaysUntilWedding { get; set; }

    /// <summary>סך הימים בין האירוסין לחתונה.</summary>
    public int TotalDays { get; set; }

    /// <summary>כמה ימים עברו מהאירוסין. לא שלילי.</summary>
    public int DaysPassed { get; set; }

    /// <summary>אחוז התקדמות 0–100 — לבד התקדמות בתצוגה.</summary>
    public int ProgressPercent { get; set; }
}
