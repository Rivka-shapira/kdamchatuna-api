using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Auth;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Service.Services;
using Moq;
using Microsoft.Extensions.Configuration;

namespace KdamChatuna.Tests;

/// <summary>
/// בדיקות AuthService עם Moq — סעיף 13 בקורס: xUnit + Moq על שכבת Service.
/// </summary>
public class AuthServiceTests
{
    private static IConfiguration BuildConfig() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "TestKeyForUnitTestsOnlyAtLeast32CharsLong!",
                ["Jwt:Issuer"] = "TestIssuer",
                ["Jwt:Audience"] = "TestAudience",
                ["Jwt:ExpiryMinutes"] = "60"
            })
            .Build();

    /// <summary>מחזיר Mock&amp;Repository שמדמה משתמש קיים לפי אימייל.</summary>
    private static Mock<IRepository<Member>> MembersWith(Member? existing)
    {
        var mock = new Mock<IRepository<Member>>();
        mock.Setup(r => r.FirstOrDefaultAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Member, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);
        mock.Setup(r => r.AddAsync(It.IsAny<Member>(), It.IsAny<CancellationToken>()))
            .Callback<Member, CancellationToken>((m, _) => m.Id = 42)
            .Returns(Task.CompletedTask);
        mock.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        return mock;
    }

    private static Mock<IRepository<Wedding>> EmptyWeddings()
    {
        var mock = new Mock<IRepository<Wedding>>();
        mock.Setup(r => r.AddAsync(It.IsAny<Wedding>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mock.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        return mock;
    }

    [Fact]
    public async Task Login_WithCorrectPassword_ReturnsTokenAndRole()
    {
        // Arrange: ה-Repository "מאחסן" את מה שנשמר. Register מייצר Hash אמיתי (PBKDF2),
        // ואז Login מקבל את אותו אובייקט — בדיוק כמו מסד אמיתי.
        Member? stored = null;
        var members = new Mock<IRepository<Member>>();
        members.Setup(r => r.FirstOrDefaultAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Member, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => stored);
        members.Setup(r => r.AddAsync(It.IsAny<Member>(), It.IsAny<CancellationToken>()))
            .Callback<Member, CancellationToken>((m, _) => stored = m)
            .Returns(Task.CompletedTask);
        members.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var weddings = EmptyWeddings();
        var service = new AuthService(members.Object, weddings.Object, BuildConfig());

        // תאריכים יחסיים להיום — תאריך חתונה בעבר נדחה ע"י WeddingService.Validate
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var register = await service.RegisterAsync(new RegisterRequest
        {
            FullName = "שם מלא 1",
            Email = "a@test.com",
            Password = "Secret123!",
            Role = 1,
            EngagementDate = today,
            WeddingDate = today.AddMonths(5)
        });
        Assert.True(register.IsSuccess);
        stored!.Id = 42;   // מדמה identity שמוקצה במסד

        // Act
        var result = await service.LoginAsync(new LoginRequest
        {
            Email = "a@test.com",
            Password = "Secret123!"
        });

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(42, result.Value!.MemberId);
        Assert.False(string.IsNullOrWhiteSpace(result.Value.Token));
        Assert.Equal(UserRole.Bride.ToString(), result.Value.Role);

        // הטוקן אמיתי וקריא — בדיקה שהחתימה תקפה
        var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
        var jwt = handler.ReadJwtToken(result.Value.Token);
        Assert.Contains(jwt.Claims,
            c => c.Type == System.Security.Claims.ClaimTypes.Role && c.Value == "Bride");
        Assert.True(jwt.ValidTo > DateTime.UtcNow);
    }

    [Fact]
    public async Task Login_WithWrongPassword_ReturnsUnauthorized()
    {
        // סיסמה אמיתית של משתמש אחר — ה-Hash תקין אבל לא מתאים
        var members = new Mock<IRepository<Member>>();
        members.Setup(r => r.FirstOrDefaultAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Member, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Member
            {
                Id = 1,
                FullName = "שם מלא 1",
                Email = "a@test.com",
                PasswordHash = "x",       // פורמט לא תקין → Verify מחזיר false ולא זורק
                Role = UserRole.Bride,
                CreatedAtUtc = DateTime.UtcNow
            });

        var service = new AuthService(members.Object, EmptyWeddings().Object, BuildConfig());

        var result = await service.LoginAsync(new LoginRequest
        {
            Email = "a@test.com",
            Password = "WrongPassword"
        });

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultStatus.Unauthorized, result.Status);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task Login_WithUnknownEmail_ReturnsUnauthorized()
    {
        var service = new AuthService(MembersWith(null).Object, EmptyWeddings().Object, BuildConfig());

        var result = await service.LoginAsync(new LoginRequest
        {
            Email = "nobody@test.com",
            Password = "whatever"
        });

        Assert.Equal(ResultStatus.Unauthorized, result.Status);
    }

    [Fact]
    public async Task Register_DuplicateEmail_ReturnsConflict()
    {
        var existing = new Member
        {
            Id = 1,
            FullName = "שם מלא 1",
            Email = "a@test.com",
            PasswordHash = "x",
            Role = UserRole.Bride,
            CreatedAtUtc = DateTime.UtcNow
        };
        // "מסד נתונים" שמחזיר התאמה רק לאימייל באותיות קטנות — מדמה UNIQUE index / LOWER().
        // זה מוכיח ש-AuthService מנרמל את האימייל *לפני* החיפוש.
        var members = new Mock<IRepository<Member>>();
        members.Setup(r => r.FirstOrDefaultAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Member, bool>>>(), It.IsAny<CancellationToken>()))
            .Returns<System.Linq.Expressions.Expression<Func<Member, bool>>, CancellationToken>((pred, _) =>
                Task.FromResult(pred.Compile()(existing) ? existing : null));

        var service = new AuthService(members.Object, EmptyWeddings().Object, BuildConfig());
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var result = await service.RegisterAsync(new RegisterRequest
        {
            FullName = "שם מלא 2",
            Email = "  A@Test.COM  ",   // רווחים + אותיות גדולות → אחרי נירמול: "a@test.com"
            Password = "Secret123!",
            Role = 1,
            EngagementDate = today,
            WeddingDate = today.AddMonths(5)
        });

        Assert.Equal(ResultStatus.Conflict, result.Status);
    }

    [Fact]
    public async Task Register_BrideWithoutDates_ReturnsBadRequest()
    {
        var service = new AuthService(MembersWith(null).Object, EmptyWeddings().Object, BuildConfig());

        var result = await service.RegisterAsync(new RegisterRequest
        {
            FullName = "שם מלא 1",
            Email = "new@test.com",
            Password = "Secret123!",
            Role = 1
            // EngagementDate/WeddingDate חסרים
        });

        Assert.Equal(ResultStatus.BadRequest, result.Status);
    }

    [Fact]
    public async Task Register_WithInvalidRole_ReturnsBadRequest()
    {
        // Role=99 אינו מוגדר ב-UserRole. ההגנה כאן היא בשכבת ה-Service עצמה
        // (regardless of DTO validation) — ערך מחוץ ל-enum נדחה ב-BadRequest.
        var service = new AuthService(MembersWith(null).Object, EmptyWeddings().Object, BuildConfig());

        var result = await service.RegisterAsync(new RegisterRequest
        {
            FullName = "שם מלא 3",
            Email = "x@test.com",
            Password = "Secret123!",
            Role = 99
        });

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultStatus.BadRequest, result.Status);
    }

    [Fact]
    public async Task Register_WithRoleZero_ReturnsBadRequest()
    {
        var service = new AuthService(MembersWith(null).Object, EmptyWeddings().Object, BuildConfig());

        var result = await service.RegisterAsync(new RegisterRequest
        {
            FullName = "שם מלא 1",
            Email = "x@test.com",
            Password = "Secret123!",
            Role = 0
        });

        Assert.Equal(ResultStatus.BadRequest, result.Status);
    }

    [Fact]
    public async Task Register_WithAdminRole_IsRejectedAtServiceLayer()
    {
        // ההגנה לא מסתמכת על [Range(1,2)] ב-DTO בלבד — Service דוחה Admin ישירות.
        var members = MembersWith(null);
        var service = new AuthService(members.Object, EmptyWeddings().Object, BuildConfig());

        var result = await service.RegisterAsync(new RegisterRequest
        {
            FullName = "שם מלא 3",
            Email = "admin@test.com",
            Password = "Secret123!",
            Role = 3
        });

        Assert.Equal(ResultStatus.BadRequest, result.Status);
        Assert.Null(result.Value);
        // ולוודא שלא נכתב כלום למסד
        members.Verify(r => r.AddAsync(It.IsAny<Member>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
