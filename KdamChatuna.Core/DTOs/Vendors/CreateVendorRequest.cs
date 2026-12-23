using System.ComponentModel.DataAnnotations;

namespace KdamChatuna.Core.DTOs.Vendors;

/// <summary>
/// יצירת בעלת מקצוע על ידי מנהלת המערכת.
/// שתי דרכים:
///   1. חשבון חדש — Email + Password (חובה).
///   2. שיוך לחשבון קיים — OwnerMemberId (משתמשת שכבר נרשמה כ-Vendor).
/// הוולידציה של "חובה או זה או זה" נבדקת ב-Service, כי DataAnnotations
/// לא יודעת לבטא תלות בין שדות.
/// </summary>
public class CreateVendorRequest
{
    [Required, MinLength(2), MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    /// <summary>הקטגוריה (שמלות / פאות / אולמות / צילום…). חייבת להיות קיימת.</summary>
    [Range(1, int.MaxValue, ErrorMessage = "יש לבחור קטגוריה")]
    public int CategoryId { get; set; }

    [Phone, MaxLength(20)]
    public string? Phone { get; set; }

    [MaxLength(200)]
    public string? Address { get; set; }

    /// <summary>
    /// שיוך לחשבון משתמש קיים (אופציונלי). אם מוגדר — מתעלמים מ-Email/Password
    /// ומייחסים את הפרופיל לחשבון הזה. חייב להיות חשבון בתפקיד Vendor
    /// שאין לו עדיין פרופיל.
    /// </summary>
    public int? OwnerMemberId { get; set; }

    /// <summary>חובה כשאין OwnerMemberId — חשבון חדש לבעלת המקצוע.</summary>
    [EmailAddress, MaxLength(200)]
    public string? Email { get; set; }

    /// <summary>חובה כשאין OwnerMemberId — סיסמה ראשונית לחשבון החדש.</summary>
    [MinLength(6), MaxLength(100)]
    public string? Password { get; set; }
}
