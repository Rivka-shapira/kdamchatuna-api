using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Wedding;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Service.Services;
using Moq;
using System.Linq.Expressions;

namespace KdamChatuna.Tests;

/// <summary>
/// בדיקות WeddingService — חישוב התקדמות וזמן שנותר, וולידציה עסקית.
/// </summary>
public class WeddingServiceTests
{
    private static WeddingService Build(Wedding? wedding)
    {
        var repo = new Mock<IRepository<Wedding>>();
        repo.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Wedding, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(wedding);
        repo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        return new WeddingService(repo.Object);
    }

    [Fact]
    public async Task GetForBride_NoWedding_ReturnsNotFound()
    {
        var svc = Build(null);

        var result = await svc.GetForBrideAsync(1);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task GetForBride_HalfwayThrough_ReturnsRoundedProgress()
    {
        // 100 ימים בין אירוסין לחתונה, 50 מהם עברו → 50%
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var wedding = new Wedding
        {
            Id = 1,
            BrideId = 1,
            EngagementDate = today.AddDays(-50),
            WeddingDate = today.AddDays(50)
        };

        var result = await Build(wedding).GetForBrideAsync(1);

        Assert.True(result.IsSuccess);
        var dto = result.Value!;
        Assert.Equal(100, dto.TotalDays);
        Assert.Equal(50, dto.DaysPassed);
        Assert.Equal(50, dto.DaysUntilWedding);
        Assert.Equal(50, dto.ProgressPercent);
    }

    [Fact]
    public async Task Update_WithWeddingBeforeEngagement_ReturnsBadRequest()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var svc = Build(new Wedding
        {
            Id = 1,
            BrideId = 1,
            EngagementDate = today,
            WeddingDate = today.AddMonths(3)
        });

        var result = await svc.UpdateAsync(1, new UpdateWeddingRequest
        {
            EngagementDate = today.AddMonths(2),
            WeddingDate = today.AddMonths(1)
        });

        Assert.Equal(ResultStatus.BadRequest, result.Status);
    }

    [Fact]
    public async Task Update_WithPastWeddingDate_ReturnsBadRequest()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var svc = Build(new Wedding
        {
            Id = 1,
            BrideId = 1,
            EngagementDate = today,
            WeddingDate = today.AddMonths(3)
        });

        var result = await svc.UpdateAsync(1, new UpdateWeddingRequest
        {
            EngagementDate = today.AddMonths(-3),
            WeddingDate = today.AddDays(-1)
        });

        Assert.Equal(ResultStatus.BadRequest, result.Status);
    }

    [Fact]
    public async Task Update_WithValidDates_SucceedsAndRecalculates()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var svc = Build(new Wedding
        {
            Id = 1,
            BrideId = 1,
            EngagementDate = today,
            WeddingDate = today.AddMonths(3)
        });

        var result = await svc.UpdateAsync(1, new UpdateWeddingRequest
        {
            EngagementDate = today,
            WeddingDate = today.AddMonths(6)
        });

        Assert.True(result.IsSuccess);
        Assert.Equal(today.AddMonths(6), result.Value!.WeddingDate);
        Assert.True(result.Value.TotalDays > 170);   // ~6 חודשים
    }

    [Fact]
    public async Task Update_NoWeddingForBride_ReturnsNotFound()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var svc = Build(null);

        var result = await svc.UpdateAsync(1, new UpdateWeddingRequest
        {
            EngagementDate = today,
            WeddingDate = today.AddMonths(3)
        });

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }
}
