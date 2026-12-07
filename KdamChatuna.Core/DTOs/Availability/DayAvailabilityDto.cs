namespace KdamChatuna.Core.DTOs.Availability;

/// <summary>
/// תמונת יום אחד עבור מסך לוח השנה של הכלה:
/// כל הסלוטים של אותו יום עם מצבם (פנוי / תפוס / חסום).
/// </summary>
public class DayAvailabilityDto
{
    /// <summary>התאריך המבוקש — "YYYY-MM-DD" (שעון ישראל).</summary>
    public string Date { get; set; } = string.Empty;

    /// <summary>הסלוטים של אותו יום, ממוין לפי שעת התחלה.</summary>
    public List<DaySlotDto> Slots { get; set; } = new();
}

/// <summary>סלוט בודד כפי שהוא מוצג ביומן היום.</summary>
public class DaySlotDto
{
    public int SlotId { get; set; }
    public int VendorId { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;

    public DateTime StartTimeUtc { get; set; }
    public DateTime EndTimeUtc { get; set; }

    /// <summary>Available | Booked | Blocked</summary>
    public string Status { get; set; } = string.Empty;

    public double DurationHours { get; set; }
}
