using System.ComponentModel.DataAnnotations;

namespace KdamChatuna.Core.DTOs.Slots;

public class CreateSlotRequest
{
    /// <summary>null = הסלוט של בעלת המקצוע המחוברת.</summary>
    public int? VendorId { get; set; }

    [Required]
    public DateTime StartTimeUtc { get; set; }

    [Required]
    public DateTime EndTimeUtc { get; set; }
}
