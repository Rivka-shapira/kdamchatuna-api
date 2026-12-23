using System.Linq.Expressions;
using AutoMapper;
using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Vendors;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Repositories;
using KdamChatuna.Service.Mapping;
using KdamChatuna.Service.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace KdamChatuna.Tests;

/// <summary>
/// בדיקות יצירת בעלת מקצוע על ידי המנהלת — המקום היחיד שבו נוצר Vendor.
/// </summary>
public class VendorServiceTests
{
    private const int CategoryId = 3;

    private static readonly IMapper Mapper = new MapperConfiguration(
        c => c.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();

    private static CreateVendorRequest NewRequest(int? ownerMemberId = null) => new()
    {
        Name = "בעלת מקצוע 1",
        CategoryId = CategoryId,
        Phone = "050-0000000",
        Address = "כתובת 1",
        Email = "vendor1@example.com",
        Password = "Secret123!",
        OwnerMemberId = ownerMemberId
    };

    private static Mock<IRepository<Member>> Members(Member? findByCall = null)
    {
        var m = new Mock<IRepository<Member>>();
        // GetByIdAsync — לנתיב השיוך לחשבון קיים
        m.Setup(r => r.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(findByCall);
        // FirstOrDefaultAsync — לבדיקת אימייל קיים; לא נמצא כברירת מחדל
        m.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Member, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Member?)null);
        m.Setup(r => r.AddAsync(It.IsAny<Member>(), It.IsAny<CancellationToken>()))
            .Callback<Member, CancellationToken>((x, _) => x.Id = 77)
            .Returns(Task.CompletedTask);
        m.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        return m;
    }

    private static Mock<IRepository<Category>> Categories(bool exists = true)
    {
        var m = new Mock<IRepository<Category>>();
        m.Setup(r => r.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(exists ? new Category { Id = CategoryId, Name = "שמלות" } : null);
        return m;
    }

    private static Mock<IVendorRepository> Vendors(List<int>? ownerIds = null)
    {
        var m = new Mock<IVendorRepository>();
        m.Setup(r => r.GetIdsByOwnerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ownerIds ?? new List<int>());
        m.Setup(r => r.AddAsync(It.IsAny<Vendor>(), It.IsAny<CancellationToken>()))
            .Callback<Vendor, CancellationToken>((v, _) => v.Id = 500)
            .Returns(Task.CompletedTask);
        m.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        return m;
    }

    private static VendorService Svc(
        Mock<IVendorRepository>? vendors = null,
        Mock<IRepository<Member>>? members = null,
        Mock<IRepository<Category>>? categories = null) =>
        new(vendors?.Object ?? Vendors().Object,
            members?.Object ?? Members().Object,
            categories?.Object ?? Categories().Object,
            Mapper,
            NullLogger<VendorService>.Instance);

    [Fact]
    public async Task Create_AsAdmin_CreatesMemberAndVendor()
    {
        var members = Members();
        var vendors = Vendors();

        var result = await Svc(vendors, members).CreateAsync("Admin", NewRequest());

        Assert.Equal(ResultStatus.Created, result.Status);
        Assert.Equal(500, result.Value!.Id);
        Assert.Equal("שמלות", result.Value.CategoryName);

        // נוצר חשבון משתמש בתפקיד Vendor
        members.Verify(r => r.AddAsync(
            It.Is<Member>(m => m.Role == UserRole.Vendor && m.Email == "vendor1@example.com"),
            It.IsAny<CancellationToken>()), Times.Once);

        // והפרופיל משויך לחשבון שנוצר
        vendors.Verify(r => r.AddAsync(
            It.Is<Vendor>(v => v.OwnerMemberId == 77 && v.CategoryId == CategoryId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_NonAdmin_ReturnsForbidden()
    {
        var result = await Svc().CreateAsync("Vendor", NewRequest());

        Assert.Equal(ResultStatus.Forbidden, result.Status);
    }

    [Fact]
    public async Task Create_MissingCategory_ReturnsBadRequest()
    {
        var result = await Svc(categories: Categories(exists: false))
            .CreateAsync("Admin", NewRequest());

        Assert.Equal(ResultStatus.BadRequest, result.Status);
    }

    [Fact]
    public async Task Create_DuplicateEmail_ReturnsConflict()
    {
        var members = Members();
        members.Setup(r => r.FirstOrDefaultAsync(
                It.IsAny<Expression<Func<Member, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Member { Id = 9, Email = "vendor1@example.com" });

        var result = await Svc(members: members).CreateAsync("Admin", NewRequest());

        Assert.Equal(ResultStatus.Conflict, result.Status);
    }

    [Fact]
    public async Task Create_WithExistingVendorOwner_ReturnsConflict()
    {
        // למשתמשת המשויכת כבר יש פרופיל — אסור שניים
        var member = new Member { Id = 12, Role = UserRole.Vendor };
        var members = Members(findByCall: member);
        var vendors = Vendors(ownerIds: new List<int> { 300 });

        var result = await Svc(vendors, members)
            .CreateAsync("Admin", NewRequest(ownerMemberId: 12));

        Assert.Equal(ResultStatus.Conflict, result.Status);
    }

    [Fact]
    public async Task Create_WithExistingBrideOwner_ReturnsBadRequest()
    {
        var members = Members(findByCall: new Member { Id = 12, Role = UserRole.Bride });

        var result = await Svc(members: members)
            .CreateAsync("Admin", NewRequest(ownerMemberId: 12));

        Assert.Equal(ResultStatus.BadRequest, result.Status);
    }

    [Fact]
    public async Task Create_PasswordIsHashed_NotStoredInPlain()
    {
        var members = Members();

        await Svc(members: members).CreateAsync("Admin", NewRequest());

        members.Verify(r => r.AddAsync(
            It.Is<Member>(m => m.PasswordHash != "Secret123!"
                               && m.PasswordHash.Contains('.')),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
