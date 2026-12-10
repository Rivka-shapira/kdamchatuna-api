namespace KdamChatuna.Core.DTOs.Tasks;

/// <summary>
/// שעה תפוסה ביום של הכלה. השרת עונה "מה קרה כאן" — הלקוח רק מצייר
/// את התצוגה (סימון אדום בטופס, רשימת שעות פנויות).
///
/// Hour הוא שעה בשעון ישראל (0–23), לא UTC — כך הלקוח לא צריך להמיר.
/// </summary>
public class BusyHourDto
{
    /// <summary>שעת ההתחלה, 0–23.</summary>
    public int Hour { get; set; }

    /// <summary>מה תופס את השעה — "task" או "appointment".</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>כותרת המשימה או שם בעלת המקצוע — לתצוגה בהודעת השגיאה.</summary>
    public string Label { get; set; } = string.Empty;
}
