namespace KdamChatuna.Core.DTOs.Vendors;

/// <summary>חשבון Vendor שאין לו עדיין פרופיל — מועמד לשיוך בעלת מקצוע.</summary>
public class LinkableMemberDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}
