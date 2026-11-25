using System.ComponentModel.DataAnnotations;

namespace KdamChatuna.Core.DTOs.Slots;

/// <summary>
/// חסימת יום שלם. שעת ההתחלה/סיום נדרשות מה-Controller — כדי שכל חישוב אזור-זמן
/// (שעון ישראל) יישאר בשכבת ה-Service, לא בישות ולא ב-DTO.
/// </summary>
public class BlockDayRequest
{
    public int? VendorId { get; set; }

    [Required]
    public DateOnly Date { get; set; }
}
