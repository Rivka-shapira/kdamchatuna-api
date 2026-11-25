using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Auth;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace KdamChatuna.Service.Services;


public class AuthService : IAuthService
{
    private readonly IRepository<Member> _members;
    private readonly IRepository<Wedding> _weddings;
    private readonly IConfiguration _config;

    public AuthService(IRepository<Member> members, IRepository<Wedding> weddings, IConfiguration config)
    {
        _members = members;
        _weddings = weddings;
        _config = config;
    }

    public async Task<Result<LoginResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        if (await _members.FirstOrDefaultAsync(m => m.Email == email, ct) is not null)
            return Result<LoginResponse>.Conflict("כתובת האימייל כבר רשומה במערכת");

        if (request.Role < 1 || !Enum.IsDefined(typeof(UserRole), (UserRole)request.Role))
            return Result<LoginResponse>.BadRequest("תפקיד לא חוקי");

        // הגנה כפולה: Admin לא נרשם דרך API ציבורי — גם בלי ModelState של ה-Controller.
        if ((UserRole)request.Role == UserRole.Admin)
            return Result<LoginResponse>.BadRequest("לא ניתן להירשם כמנהל מערכת");

        var role = (UserRole)request.Role;

        // ולידציה תלוית-נתונים של תאריכי החתונה — שוכנת ב-Service (סעיף 2 בקורס).
        DateOnly? engagement = null, weddingDate = null;
        if (role == UserRole.Bride)
        {
            if (request.EngagementDate is null || request.WeddingDate is null)
                return Result<LoginResponse>.BadRequest("לכלה נדרשים תאריך אירוסין ותאריך חתונה");

            var err = WeddingService.Validate(request.EngagementDate.Value, request.WeddingDate.Value);
            if (err is not null)
                return Result<LoginResponse>.BadRequest(err);

            engagement = request.EngagementDate;
            weddingDate = request.WeddingDate;
        }

        var member = new Member
        {
            FullName = request.FullName.Trim(),
            Email = email,
            PasswordHash = HashPassword(request.Password),
            Role = role,
            CreatedAtUtc = DateTime.UtcNow
        };

        await _members.AddAsync(member, ct);
        await _members.SaveChangesAsync(ct);

        if (role == UserRole.Bride)
        {
            await _weddings.AddAsync(new Wedding
            {
                BrideId = member.Id,
                EngagementDate = engagement!.Value,
                WeddingDate = weddingDate!.Value
            }, ct);
            await _weddings.SaveChangesAsync(ct);
        }

        return Result<LoginResponse>.Created(Build(member));
    }

    public async Task<Result<LoginResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var member = await _members.FirstOrDefaultAsync(m => m.Email == email, ct);

        if (member is null || !Verify(request.Password, member.PasswordHash))
            return Result<LoginResponse>.Unauthorized("אימייל או סיסמה שגויים");

        return Result<LoginResponse>.Ok(Build(member));
    }

    private LoginResponse Build(Member m) => new()
    {
        MemberId = m.Id,
        FullName = m.FullName,
        Role = m.Role.ToString(),
        Token = GenerateToken(m)
    };

    private string GenerateToken(Member m)
    {
        var jwt = _config.GetSection("Jwt");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt["Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, m.Id.ToString()),
            new(ClaimTypes.NameIdentifier, m.Id.ToString()),
            new(ClaimTypes.Email, m.Email),
            new(ClaimTypes.Name, m.FullName),
            new(ClaimTypes.Role, m.Role.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: jwt["Issuer"],
            audience: jwt["Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(int.Parse(jwt["ExpiryMinutes"] ?? "240")),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt,
            100_000, HashAlgorithmName.SHA256, 32);
        return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    private static bool Verify(string password, string stored)
    {
        var parts = stored.Split('.');
        if (parts.Length != 2) return false;

        var salt = Convert.FromBase64String(parts[0]);
        var expected = Convert.FromBase64String(parts[1]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt,
            100_000, HashAlgorithmName.SHA256, 32);

        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}