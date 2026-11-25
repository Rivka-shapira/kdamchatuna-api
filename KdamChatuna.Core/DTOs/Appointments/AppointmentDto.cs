namespace KdamChatuna.Core.DTOs.Appointments;

/// <summary>
/// תגובת יצירת פגישה. שדות שטוחים בלבד — אין navigation properties,
/// ולכן אין סכנת object-cycle ב-JSON.
/// </summary>
public class AppointmentDto
{
    public int Id { get; set; }
    public int SlotId { get; set; }
    public int BrideId { get; set; }
    public int BrideTaskId { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    // פרטי הסלוט — כדי שהלקוח יוכל להציג אישור בלי קריאה נוספת
    public DateTime StartTimeUtc { get; set; }
    public DateTime EndTimeUtc { get; set; }
    public string VendorName { get; set; } = string.Empty;
}
