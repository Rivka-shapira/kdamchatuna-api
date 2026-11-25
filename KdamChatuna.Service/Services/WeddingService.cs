using KdamChatuna.Core.Common;
using KdamChatuna.Core.DTOs.Wedding;
using KdamChatuna.Core.Entities;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Services;

namespace KdamChatuna.Service.Services;

public class WeddingService : IWeddingService
{
    private readonly IRepository<Wedding> _weddings;

    public WeddingService(IRepository<Wedding> weddings) => _weddings = weddings;

    public async Task<Result<WeddingDto>> GetForBrideAsync(int brideId, CancellationToken ct = default)
    {
        var wedding = await _weddings.FirstOrDefaultAsync(w => w.BrideId == brideId, ct);
        if (wedding is null)
            return Result<WeddingDto>.NotFound("לא נמצאה חתונה למשתמשת");

        return Result<WeddingDto>.Ok(Map(wedding));
    }

    public async Task<Result<WeddingDto>> UpdateAsync(
        int brideId, UpdateWeddingRequest request, CancellationToken ct = default)
    {
        var validation = Validate(request.EngagementDate, request.WeddingDate);
        if (validation is not null)
            return Result<WeddingDto>.BadRequest(validation);

        var wedding = await _weddings.FirstOrDefaultAsync(w => w.BrideId == brideId, ct);
        if (wedding is null)
            return Result<WeddingDto>.NotFound("לא נמצאה חתונה למשתמשת");

        // FirstOrDefaultAsync עובד עם AsNoTracking — צריך Update כדי ש-EF יעקוב אחרי השינוי
        wedding.EngagementDate = request.EngagementDate;
        wedding.WeddingDate = request.WeddingDate;
        _weddings.Update(wedding);
        await _weddings.SaveChangesAsync(ct);

        return Result<WeddingDto>.Ok(Map(wedding));
    }

    /// <summary>ולידציה עסקית — תלוית-נתונים, ולכן שוכנת ב-Service ולא ב-Controller.</summary>
    internal static string? Validate(DateOnly engagement, DateOnly wedding)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        if (wedding <= engagement)
            return "תאריך החתונה חייב להיות אחרי תאריך האירוסין";

        if (wedding < today)
            return "תאריך החתונה חייב להיות היום או בעתיד";

        return null;
    }

    internal static WeddingDto Map(Wedding w)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var totalDays = w.WeddingDate.DayNumber - w.EngagementDate.DayNumber;

        var daysUntil = w.WeddingDate.DayNumber - today.DayNumber;
        var daysPassed = Math.Clamp(today.DayNumber - w.EngagementDate.DayNumber, 0, Math.Max(totalDays, 0));

        var progress = totalDays <= 0
            ? 100
            : (int)Math.Round(daysPassed * 100.0 / totalDays);

        return new WeddingDto
        {
            Id = w.Id,
            EngagementDate = w.EngagementDate,
            WeddingDate = w.WeddingDate,
            DaysUntilWedding = daysUntil,
            TotalDays = totalDays,
            DaysPassed = daysPassed,
            ProgressPercent = Math.Clamp(progress, 0, 100)
        };
    }
}
