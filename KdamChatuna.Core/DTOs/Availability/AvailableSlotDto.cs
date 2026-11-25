namespace KdamChatuna.Core.DTOs.Availability;

/// <summary>חלון זמן פנוי שמתאים למשימה של הכלה.</summary>
public class AvailableSlotDto
{
    public int SlotId { get; set; }
    public int VendorId { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public string? VendorPhone { get; set; }
    public string CategoryName { get; set; } = string.Empty;

    public DateTime StartTimeUtc { get; set; }
    public DateTime EndTimeUtc { get; set; }

    /// <summary>משך החלון בשעות (עשרוני) — להצגה בצד הלקוח.</summary>
    public double DurationHours { get; set; }
}
