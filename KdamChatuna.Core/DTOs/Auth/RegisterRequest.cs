using System.ComponentModel.DataAnnotations;

namespace KdamChatuna.Core.DTOs.Auth;

public class RegisterRequest
{
    [Required, MinLength(2), MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(6)]
    public string Password { get; set; } = string.Empty;

    /// <summary>1=Bride, 2=Vendor. Admin (3) אינו ניתן לרישום עצמי.</summary>
    [Range(1, 2)]
    public int Role { get; set; }

    /// <summary>חובה לכלה. לבעלת מקצוע — מתעלמים.</summary>
    public DateOnly? EngagementDate { get; set; }

    /// <summary>חובה לכלה. לבעלת מקצוע — מתעלמים.</summary>
    public DateOnly? WeddingDate { get; set; }
}
