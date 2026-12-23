using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Vendors;

namespace KdamChatuna.Core.Interfaces.Services;

/// <summary>ניהול פרופילי בעלות מקצוע — יצירה על ידי מנהלת המערכת.</summary>
public interface IVendorService
{
    /// <summary>
    /// יוצר בעלת מקצוע: חשבון משתמש בתפקיד Vendor (או שיוך לחשבון קיים)
    /// ופרופיל Vendor המשויך אליו. Admin בלבד.
    /// </summary>
    Task<Result<VendorDto>> CreateAsync(
        string requesterRole, CreateVendorRequest request, CancellationToken ct = default);

    /// <summary>חשבונות Vendor שעדיין אין להם פרופיל — מועמדים לשיוך. Admin בלבד.</summary>
    Task<Result<List<LinkableMemberDto>>> GetLinkableMembersAsync(
        string requesterRole, CancellationToken ct = default);
}
