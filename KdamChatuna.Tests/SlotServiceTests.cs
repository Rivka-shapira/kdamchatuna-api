using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Slots;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Enums;
using KdamChatuna.Core.Interfaces.Repositories;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Service.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Linq.Expressions;

namespace KdamChatuna.Tests;

/// <summary>
/// בדיקות SlotService — בעלות מקצוע 100 ו-200 (Owner=7), מנהל=1.
/// </summary>
public class SlotServiceTests
{
    private const int OwnerId = 7;
    private const int VendorA = 100;
    private const int VendorB = 200;
    private const int AdminId = 1;

    private static Mock<IVendorRepository> Vendors(List<int>? ownedIds = null, Vendor? byId = null)
    {
        var m = new Mock<IVendorRepository>();
        m.Setup(r => r.GetIdsByOwnerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ownedIds ?? new List<int> { VendorA });
        m.Setup(r => r.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(byId ?? new Vendor { Id = VendorA, Name = "בעלת מקצוע 1", OwnerMemberId = OwnerId });
        return m;
    }

    private static Mock<ISlotRepository> Slots(
        List<ServiceSlot>? existing = null, bool overlap = false)
    {
        var m = new Mock<ISlotRepository>();
        m.Setup(r => r.GetByVendorNoTrackingAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing ?? new List<ServiceSlot>());
        m.Setup(r => r.GetByVendorAsync(It.IsAny<int?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing ?? new List<ServiceSlot>());
        m.Setup(r => r.HasOverlapAsync(It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<int?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(overlap);
        m.Setup(r => r.AddAsync(It.IsAny<ServiceSlot>(), It.IsAny<CancellationToken>()))
            .Callback<ServiceSlot, CancellationToken>((s, _) => s.Id = 999)
            .Returns(Task.CompletedTask);
        m.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        return m;
    }

    private static SlotService Svc(ISlotRepository slots, IVendorRepository? vendors = null) =>
        new(slots, vendors ?? Vendors().Object, NullLogger<SlotService>.Instance);

    /// <summary>מחר ב-10:00 שעון ישראל, בתור UTC.</summary>
    private static DateTime TomorrowAt(int israelHour) =>
        IsraelTime.FromIsraelLocal(DateTime.UtcNow.Date.AddDays(1).AddHours(israelHour));

    [Fact]
    public async Task Create_AsVendor_CreatesSlotWithAvailableStatus()
    {
        var slots = Slots();
        var result = await Svc(slots.Object).CreateAsync(OwnerId, "Vendor", new CreateSlotRequest
        {
            StartTimeUtc = TomorrowAt(10),
            EndTimeUtc = TomorrowAt(12)
        });

        Assert.True(result.IsSuccess);
        Assert.Equal(ResultStatus.Created, result.Status);
        Assert.Equal("Available", result.Value!.Status);
        Assert.Equal(VendorA, result.Value.VendorId);
        Assert.Equal(2, result.Value.DurationHours);
    }

    [Fact]
    public async Task Create_WithOverlap_ReturnsConflict()
    {
        var result = await Svc(Slots(overlap: true).Object).CreateAsync(OwnerId, "Vendor", new CreateSlotRequest
        {
            StartTimeUtc = TomorrowAt(10),
            EndTimeUtc = TomorrowAt(12)
        });

        Assert.Equal(ResultStatus.Conflict, result.Status);
    }

    [Theory]
    [InlineData(12, 10)]   // סיום לפני התחלה
    [InlineData(10, 10)]   // אפס אורך
    public async Task Create_WithInvalidRange_ReturnsBadRequest(int startHour, int endHour)
    {
        var result = await Svc(Slots().Object).CreateAsync(OwnerId, "Vendor", new CreateSlotRequest
        {
            StartTimeUtc = TomorrowAt(startHour),
            EndTimeUtc = TomorrowAt(endHour)
        });

        Assert.Equal(ResultStatus.BadRequest, result.Status);
    }

    [Fact]
    public async Task Create_ShorterThan30Minutes_ReturnsBadRequest()
    {
        var start = TomorrowAt(10);
        var result = await Svc(Slots().Object).CreateAsync(OwnerId, "Vendor", new CreateSlotRequest
        {
            StartTimeUtc = start,
            EndTimeUtc = start.AddMinutes(20)
        });

        Assert.Equal(ResultStatus.BadRequest, result.Status);
    }

    [Fact]
    public async Task Create_InThePast_ReturnsBadRequest()
    {
        var start = IsraelTime.FromIsraelLocal(DateTime.UtcNow.Date.AddDays(-1).AddHours(10));
        var result = await Svc(Slots().Object).CreateAsync(OwnerId, "Vendor", new CreateSlotRequest
        {
            StartTimeUtc = start,
            EndTimeUtc = start.AddHours(2)
        });

        Assert.Equal(ResultStatus.BadRequest, result.Status);
    }

    [Fact]
    public async Task Create_ForAnotherVendorsProfile_ReturnsForbidden()
    {
        // המשתמש הוא בעלים של VendorA בלבד — מנסה ליצור עבור VendorB
        var result = await Svc(Slots().Object).CreateAsync(OwnerId, "Vendor", new CreateSlotRequest
        {
            VendorId = VendorB,
            StartTimeUtc = TomorrowAt(10),
            EndTimeUtc = TomorrowAt(12)
        });

        Assert.Equal(ResultStatus.Forbidden, result.Status);
    }

    [Fact]
    public async Task Create_AsBride_ReturnsForbidden()
    {
        var result = await Svc(Slots().Object).CreateAsync(OwnerId, "Bride", new CreateSlotRequest
        {
            StartTimeUtc = TomorrowAt(10),
            EndTimeUtc = TomorrowAt(12)
        });

        Assert.Equal(ResultStatus.Forbidden, result.Status);
    }

    [Fact]
    public async Task BlockDay_CreatesFullDaySlot_Minus2Offset()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5));
        var result = await Svc(Slots().Object).BlockDayAsync(OwnerId, "Vendor", new BlockDayRequest { Date = date });

        Assert.Equal(ResultStatus.Created, result.Status);
        Assert.Equal("Blocked", result.Value!.Status);

        // יום חסום מתחיל ב-22:00 UTC של היום הקודם (= חצות ישראל).
        // משווים תאריכים מלאים, לא Day — אחרת בדיקה שמתחילה ב-26 בחודש
        // הייתה נשברת ברגע ש-"5 ימים קדימה" עובר לחודש הבא.
        var expectedStart = new DateTime(date.Year, date.Month, date.Day, 22, 0, 0, DateTimeKind.Utc)
            .AddDays(-1);
        Assert.Equal(expectedStart, result.Value.StartTimeUtc);
        Assert.Equal(DateTimeKind.Utc, result.Value.StartTimeUtc.Kind);

        // ומסתיים רגע לפני חצות ישראל של היום שאחרי (21:59:59.999999 UTC)
        var expectedEnd = new DateTime(date.Year, date.Month, date.Day, 22, 0, 0, DateTimeKind.Utc)
            .AddTicks(-10);
        Assert.Equal(expectedEnd, result.Value.EndTimeUtc);
    }

    [Fact]
    public async Task BlockDay_WithBookedSlotThatDay_ReturnsConflict()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5));
        var existing = new List<ServiceSlot>
        {
            new()
            {
                Id = 1,
                VendorId = VendorA,
                StartTimeUtc = IsraelTime.FromIsraelLocal(DateTime.UtcNow.Date.AddDays(5).AddHours(10)),
                EndTimeUtc = IsraelTime.FromIsraelLocal(DateTime.UtcNow.Date.AddDays(5).AddHours(12)),
                Status = SlotStatus.Booked
            }
        };

        var result = await Svc(Slots(existing).Object).BlockDayAsync(OwnerId, "Vendor",
            new BlockDayRequest { Date = date });

        Assert.Equal(ResultStatus.Conflict, result.Status);
    }

    [Fact]
    public async Task BlockDay_AlreadyBlocked_IsIdempotent()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5));
        var bounds = IsraelTime.StartOfDayUtc(date);
        var existing = new List<ServiceSlot>
        {
            new()
            {
                Id = 55,
                VendorId = VendorA,
                StartTimeUtc = bounds,
                EndTimeUtc = IsraelTime.EndOfDayUtc(date),
                Status = SlotStatus.Blocked
            }
        };

        var result = await Svc(Slots(existing).Object).BlockDayAsync(OwnerId, "Vendor",
            new BlockDayRequest { Date = date });

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(55, result.Value!.Id);
    }

    [Fact]
    public async Task BlockDay_AlreadyBlockedWithPostgresMicrosecondPrecision_StillIdempotent()
    {
        // רגרסיה: PostgreSQL (timestamptz) שומר 6 ספרות אחרי הנקודה, לא 7.
        // יום חסום שנקרא מהמסד מסתיים ב-21:59:59.999999 ולא 21:59:59.9999999 —
        // השוואת "הכלה" מדויקת נכשלה (יצרה סלוט חסום כפול). כאן מדמים בדיוק את מה שהמסד מחזיר.
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5));
        var start = IsraelTime.StartOfDayUtc(date);
        var endFromDb = new DateTime(start.AddDays(1).Ticks - 10, DateTimeKind.Utc); // µs precision

        var existing = new List<ServiceSlot>
        {
            new()
            {
                Id = 77,
                VendorId = VendorA,
                StartTimeUtc = start,
                EndTimeUtc = endFromDb,
                Status = SlotStatus.Blocked
            }
        };
        var slots = Slots(existing);

        var result = await Svc(slots.Object).BlockDayAsync(OwnerId, "Vendor",
            new BlockDayRequest { Date = date });

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(77, result.Value!.Id);
        slots.Verify(r => r.AddAsync(It.IsAny<ServiceSlot>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task BlockDay_SwallowsAvailableSlotsThatDay()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5));
        var slots = Slots(new List<ServiceSlot>
        {
            new()
            {
                Id = 1,
                VendorId = VendorA,
                StartTimeUtc = IsraelTime.FromIsraelLocal(DateTime.UtcNow.Date.AddDays(5).AddHours(10)),
                EndTimeUtc = IsraelTime.FromIsraelLocal(DateTime.UtcNow.Date.AddDays(5).AddHours(12)),
                Status = SlotStatus.Available
            }
        });
        slots.Setup(r => r.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ServiceSlot { Id = 1, VendorId = VendorA });

        await Svc(slots.Object).BlockDayAsync(OwnerId, "Vendor", new BlockDayRequest { Date = date });

        slots.Verify(r => r.Remove(It.IsAny<ServiceSlot>()), Times.Once);
    }

    [Fact]
    public async Task Delete_BookedSlot_ReturnsConflict()
    {
        var slots = Slots();
        slots.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ServiceSlot { Id = 1, VendorId = VendorA, Status = SlotStatus.Booked });

        var result = await Svc(slots.Object).DeleteAsync(1, OwnerId, "Vendor");

        Assert.Equal(ResultStatus.Conflict, result.Status);
    }

    [Fact]
    public async Task Delete_AnotherVendorsSlot_ReturnsForbidden()
    {
        var slots = Slots();
        slots.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ServiceSlot { Id = 1, VendorId = VendorB, Status = SlotStatus.Available });

        var result = await Svc(slots.Object).DeleteAsync(1, OwnerId, "Vendor");

        Assert.Equal(ResultStatus.Forbidden, result.Status);
    }

    [Fact]
    public async Task Delete_AvailableSlot_Succeeds()
    {
        var slots = Slots();
        slots.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ServiceSlot { Id = 1, VendorId = VendorA, Status = SlotStatus.Available });

        var result = await Svc(slots.Object).DeleteAsync(1, OwnerId, "Vendor");

        Assert.Equal(ResultStatus.NoContent, result.Status);
    }

    [Fact]
    public async Task Unblock_BlockedSlot_BecomesAvailable()
    {
        var slots = Slots();
        slots.Setup(r => r.GetTrackedWithVendorAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ServiceSlot
            {
                Id = 1,
                VendorId = VendorA,
                Status = SlotStatus.Blocked,
                StartTimeUtc = DateTime.UtcNow.AddDays(3),
                EndTimeUtc = DateTime.UtcNow.AddDays(3).AddHours(24)
            });

        var result = await Svc(slots.Object).UnblockAsync(1, OwnerId, "Vendor");

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal("Available", result.Value!.Status);
    }

    [Fact]
    public async Task Unblock_AvailableSlot_ReturnsBadRequest()
    {
        var slots = Slots();
        slots.Setup(r => r.GetTrackedWithVendorAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ServiceSlot { Id = 1, VendorId = VendorA, Status = SlotStatus.Available });

        var result = await Svc(slots.Object).UnblockAsync(1, OwnerId, "Vendor");

        Assert.Equal(ResultStatus.BadRequest, result.Status);
    }

    [Fact]
    public async Task List_AsAdmin_SeesAllVendors()
    {
        var all = new List<ServiceSlot>
        {
            new() { Id = 1, VendorId = VendorA, StartTimeUtc = DateTime.UtcNow.AddDays(1), EndTimeUtc = DateTime.UtcNow.AddDays(1).AddHours(1), Vendor = new Vendor { Id = VendorA } },
            new() { Id = 2, VendorId = VendorB, StartTimeUtc = DateTime.UtcNow.AddDays(2), EndTimeUtc = DateTime.UtcNow.AddDays(2).AddHours(1), Vendor = new Vendor { Id = VendorB } }
        };
        var slots = Slots(all);

        var result = await Svc(slots.Object).ListAsync(AdminId, "Admin", null, null);

        Assert.Equal(2, result.Value!.Count);
        slots.Verify(r => r.GetByVendorAsync(null, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task List_IgnoresVendorIdFilterForVendorRole()
    {
        // בעל VendorA מבקש vendorId=200 (של אחר) — לא רואה כלום ממנו.
        // בפועל הוא אמור לקבל רק את 100: השאילתה עם VendorA, וסינון הזיכרון משאיר רק 100.
        var all = new List<ServiceSlot>
        {
            new() { Id = 1, VendorId = VendorA, StartTimeUtc = DateTime.UtcNow.AddDays(1), EndTimeUtc = DateTime.UtcNow.AddDays(1).AddHours(1), Vendor = new Vendor { Id = VendorA } },
            new() { Id = 2, VendorId = VendorB, StartTimeUtc = DateTime.UtcNow.AddDays(2), EndTimeUtc = DateTime.UtcNow.AddDays(2).AddHours(1), Vendor = new Vendor { Id = VendorB } }
        };
        var slots = Slots(all);

        var result = await Svc(slots.Object).ListAsync(OwnerId, "Vendor", VendorB, null);

        Assert.Single(result.Value!);
        Assert.Equal(VendorA, result.Value![0].VendorId);
        slots.Verify(r => r.GetByVendorAsync(VendorA, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task List_MultipleOwnedVendors_SeesOnlyTheirOwn()
    {
        // משתמש שולט בשתי בעלות מקצוע — רואה את שתיהן ולא זרות
        var all = new List<ServiceSlot>
        {
            new() { Id = 1, VendorId = VendorA, StartTimeUtc = DateTime.UtcNow.AddDays(1), EndTimeUtc = DateTime.UtcNow.AddDays(1).AddHours(1), Vendor = new Vendor { Id = VendorA } },
            new() { Id = 2, VendorId = VendorB, StartTimeUtc = DateTime.UtcNow.AddDays(2), EndTimeUtc = DateTime.UtcNow.AddDays(2).AddHours(1), Vendor = new Vendor { Id = VendorB } },
            new() { Id = 3, VendorId = 300, StartTimeUtc = DateTime.UtcNow.AddDays(3), EndTimeUtc = DateTime.UtcNow.AddDays(3).AddHours(1), Vendor = new Vendor { Id = 300 } }
        };
        var slots = Slots(all);
        var vendors = Vendors(new List<int> { VendorA, VendorB });

        var result = await Svc(slots.Object, vendors.Object).ListAsync(OwnerId, "Vendor", null, null);

        Assert.Equal(2, result.Value!.Count);
        Assert.DoesNotContain(result.Value!, s => s.VendorId == 300);
        // שאילתה אחת עם null (כל הסלוטים) + סינון בזיכרון
        slots.Verify(r => r.GetByVendorAsync(null, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task List_VendorWithNoVendorProfile_ReturnsEmpty()
    {
        var slots = Slots(new List<ServiceSlot>());
        var vendors = Vendors(new List<int>());

        var result = await Svc(slots.Object, vendors.Object).ListAsync(OwnerId, "Vendor", null, null);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value!);
    }

    [Fact]
    public async Task List_AsBride_ReturnsForbidden()
    {
        var result = await Svc(Slots().Object).ListAsync(OwnerId, "Bride", null, null);

        Assert.Equal(ResultStatus.Forbidden, result.Status);
    }
}
