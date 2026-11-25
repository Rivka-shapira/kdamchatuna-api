namespace KdamChatuna.Core.DTOs.Slots;

/// <summary>סלוט כפי שבעלת המקצוע רואה אותו — כולל Status ופרטי הכלה שקבעה (אם יש).</summary>
public class SlotDto
{
    public int Id { get; set; }
    public int VendorId { get; set; }
    public DateTime StartTimeUtc { get; set; }
    public DateTime EndTimeUtc { get; set; }
    public string Status { get; set; } = string.Empty;
    public double DurationHours { get; set; }

    // מוצג רק כש-Status=Booked
    public string? BookedByBrideName { get; set; }
    public int? AppointmentId { get; set; }
}
