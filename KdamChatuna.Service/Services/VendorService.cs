using System.Security.Cryptography;
using System.Text;
using AutoMapper;
using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Vendors;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Repositories;
using KdamChatuna.Core.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace KdamChatuna.Service.Services;

/// <summary>
/// יצירת פרופיל בעלת מקצוע על ידי המנהלת, יחד עם חשבון הכניסה שלה.
/// המקום היחיד שבו נוצר Vendor — כדי שאין שני מקומות שיוצרים אותו
/// בכללים שונים.
/// </summary>
public class VendorService : IVendorService
{
    private const string RoleAdmin = "Admin";

    private readonly IVendorRepository _vendors;
    private readonly IRepository<Member> _members;
    private readonly IRepository<Category> _categories;
    private readonly IMapper _mapper;
    private readonly ILogger<VendorService> _logger;

    public VendorService(
        IVendorRepository vendors,
        IRepository<Member> members,
        IRepository<Category> categories,
        IMapper mapper,
        ILogger<VendorService> logger)
    {
        _vendors = vendors;
        _members = members;
        _categories = categories;
        _mapper = mapper;
        _logger = logger;
    }

    public async Task<Result<VendorDto>> CreateAsync(
        string requesterRole, CreateVendorRequest request, CancellationToken ct = default)
    {
        if (requesterRole != RoleAdmin)
            return Result<VendorDto>.Forbidden("רק מנהלת המערכת יכולה לפתוח בעלת מקצוע חדשה");

        // הקטגוריה חייבת להיות קיימת — אחרת ה-FK ייפול בסוף עם שגיאה לא ברורה
        if (await _categories.GetByIdAsync(request.CategoryId, ct) is null)
            return Result<VendorDto>.BadRequest("הקטגוריה לא נמצאה");

        Member owner;

        if (request.OwnerMemberId is int ownerId)
        {
            // שיוך לחשבון קיים — משתמשת שכבר נרשמה כ-Vendor וממתינה לפרופיל.
            var existing = await _members.GetByIdAsync(ownerId, ct);
            if (existing is null)
                return Result<VendorDto>.NotFound("המשתמשת לא נמצאה");

            if (existing.Role != UserRole.Vendor)
                return Result<VendorDto>.BadRequest(
                    "המשתמשת המשויכת אינה בעלת מקצוע (תפקיד לא מתאים)");

            owner = existing;

            // למשתמשת יכולה להיות בעלת מקצוע אחת בלבד — אחרת אי אפשר לדעת
            // לאיזו מהן שייכים הסלוטים שהיא פותחת.
            var owned = await _vendors.GetIdsByOwnerAsync(owner.Id, ct);
            if (owned.Count > 0)
                return Result<VendorDto>.Conflict("למשתמשת זו כבר יש פרופיל בעלת מקצוע");
        }
        else
        {
            // חשבון חדש — דורש אימייל וסיסמה. הוולידציה כאן ולא ב-DTO כי
            // התלות היא בין שדות (אם יש OwnerMemberId — אין צורך בהם).
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
                return Result<VendorDto>.BadRequest("לחשבון חדש נדרשים דואר אלקטרוני וסיסמה");

            // האימייל חייב להיות פנוי — יש עליו אינדקס ייחודי.
            var email = request.Email.Trim().ToLowerInvariant();
            if (await _members.FirstOrDefaultAsync(m => m.Email == email, ct) is not null)
                return Result<VendorDto>.Conflict("כתובת האימייל כבר רשומה במערכת");

            owner = new Member
            {
                FullName = request.Name.Trim(),
                Email = email,
                PasswordHash = HashPassword(request.Password),
                Role = UserRole.Vendor,
                CreatedAtUtc = DateTime.UtcNow
            };

            await _members.AddAsync(owner, ct);
            await _members.SaveChangesAsync(ct);
        }

        var vendor = new Vendor
        {
            Name = request.Name.Trim(),
            Phone = request.Phone?.Trim(),
            Address = request.Address?.Trim(),
            CategoryId = request.CategoryId,
            OwnerMemberId = owner.Id
        };

        await _vendors.AddAsync(vendor, ct);
        await _vendors.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Vendor {VendorId} created by admin, owner member {OwnerId}", vendor.Id, owner.Id);

        // טוענים את הקטגוריה כדי שה-DTO יחזיר את שמה
        vendor.Category = await _categories.GetByIdAsync(vendor.CategoryId, ct) ?? vendor.Category;
        return Result<VendorDto>.Created(_mapper.Map<VendorDto>(vendor));
    }

    /// <summary>
    /// חשבונות בתפקיד Vendor שאין להם עדיין פרופיל בעלת מקצוע — מועמדים
    /// לשיוך בטופס "בעלת מקצוע חדשה". Admin בלבד.
    /// </summary>
    public async Task<Result<List<LinkableMemberDto>>> GetLinkableMembersAsync(
        string requesterRole, CancellationToken ct = default)
    {
        if (requesterRole != RoleAdmin)
            return Result<List<LinkableMemberDto>>.Forbidden("רק מנהלת המערכת יכולה לראות את החשבונות");

        var vendorMembers = await _members.ListAsync(m => m.Role == UserRole.Vendor, ct);
        var linked = new HashSet<int>();
        foreach (var m in vendorMembers)
        {
            var ids = await _vendors.GetIdsByOwnerAsync(m.Id, ct);
            if (ids.Count > 0) linked.Add(m.Id);
        }

        var list = vendorMembers
            .Where(m => !linked.Contains(m.Id))
            .OrderBy(m => m.FullName, StringComparer.Ordinal)
            .Select(m => new LinkableMemberDto { Id = m.Id, FullName = m.FullName, Email = m.Email })
            .ToList();

        return Result<List<LinkableMemberDto>>.Ok(list);
    }

    // אותו אלגוריתם בדיוק כמו AuthService — PBKDF2-SHA256, 100,000 איטרציות,
    // מלח אקראי לכל סיסמה. הוספתי כאן כדי לא לתלות את שכבת הניהול באימות
    // דרך הקונטרולר — אבל הכלל חייב להישאר זהה.
    private static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt,
            100_000, HashAlgorithmName.SHA256, 32);
        return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }
}
