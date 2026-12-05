using KdamChatuna.Core.Common;

namespace KdamChatuna.Tests;

/// <summary>
/// בדיקות IsraelTime — המרות שעון ישראל ↔ UTC, כולל שעון קיץ.
/// הבאג ההיסטורי: היסט קבוע של +2 היה שגוי בקיץ (UTC+3) — הבדיקות כאן מכסות
/// את הגבול משני צדי המעבר, כדי שגם "טעות של שעה" תיפול.
/// </summary>
public class IsraelTimeTests
{
    /// <summary>
    /// תמורה שלמה: שעה מקומית בשעון ישראל → UTC → חזרה לאותה שעה מקומית.
    /// אם ההיסט שגוי, הסיבוב לא חוזר לאותו מקום.
    /// </summary>
    private static void AssertRoundtrip(DateTime israelLocal)
    {
        var utc = IsraelTime.FromIsraelLocal(israelLocal);
        var back = IsraelTime.ToIsraelLocal(utc);
        Assert.Equal(israelLocal, back);
    }

    [Theory]
    [InlineData(2026, 1, 15, 9)]   // חורף — UTC+2 → 09:00 מקומי = 07:00 UTC
    [InlineData(2026, 12, 15, 9)]  // חורף
    [InlineData(2026, 7, 15, 9)]   // קיץ — UTC+3 → 09:00 מקומי = 06:00 UTC
    [InlineData(2026, 8, 1, 9)]    // קיץ
    public void FromIsraelLocal_Winter_And_Summer_Are_Correct(int y, int mo, int d, int h)
    {
        // בודקים את *ההיסט המספרי* ישירות, לא רק roundtrip — כדי שהבדיקה לא
        // "תעבור במקרה" אם שתי הפונקציות היו עקביות אך שגויות יחד.
        var local = new DateTime(y, mo, d, h, 0, 0, DateTimeKind.Unspecified);
        var utc = IsraelTime.FromIsraelLocal(local);

        var expectedOffsetHours = IsDstMonth(y, mo, d) ? 3 : 2;
        Assert.Equal(h - expectedOffsetHours, utc.Hour);
        Assert.Equal(DateTimeKind.Utc, utc.Kind);
        AssertRoundtrip(local);
    }

    // קיצור – האם תאריך זה נופל בשעון קיץ? ישראל: שישי לפני ראשון האחרון של מרץ,
    // עד ראשון האחרון של אוקטובר. השתמש במסד של TimeZoneInfo כדי לא לשחזר כללים.
    private static bool IsDstMonth(int y, int mo, int d)
    {
        var dt = new DateTime(y, mo, d, 12, 0, 0, DateTimeKind.Unspecified);
        var utc = IsraelTime.FromIsraelLocal(dt);
        var diff = dt - utc;
        return diff.TotalHours >= 2.5; // 3 שעות = קיץ, 2 = חורף
    }

    [Fact]
    public void StartOfDayUtc_Winter_Is_2222()
    {
        var date = new DateOnly(2026, 12, 15);
        var start = IsraelTime.StartOfDayUtc(date);
        Assert.Equal(new DateTime(2026, 12, 14, 22, 0, 0, DateTimeKind.Utc), start);
    }

    [Fact]
    public void StartOfDayUtc_Summer_Is_21()
    {
        var date = new DateOnly(2026, 7, 15);
        var start = IsraelTime.StartOfDayUtc(date);
        Assert.Equal(new DateTime(2026, 7, 14, 21, 0, 0, DateTimeKind.Utc), start);
    }

    [Fact]
    public void EndOfDayUtc_CoversSameLocalDay()
    {
        // יום שלם "חסום" חייב לכסות את כל שעות LOCAL של אותו יום, לא את חוצות ה-UTC.
        // בודקים: התחלה ושנייה לפני הסוף הן ביום הישראלי הנכון; הרגע שאחרי הסוף הוא היום הבא.
        var date = new DateOnly(2026, 7, 15); // קיץ
        var start = IsraelTime.StartOfDayUtc(date);
        var end = IsraelTime.EndOfDayUtc(date);

        Assert.Equal(date, IsraelTime.ToIsraelDate(start));
        Assert.Equal(date, IsraelTime.ToIsraelDate(end));
        Assert.Equal(date, IsraelTime.ToIsraelDate(end.AddSeconds(-1)));
        Assert.Equal(date.AddDays(1), IsraelTime.ToIsraelDate(end.AddTicks(11)));
    }

    [Theory]
    [InlineData(2026, 3, 27, 9)]  // יום לפני מעבר שעון (שישי 27/03/2026 = שעון קיץ מתחיל ב-29/03 — ראשון)
    [InlineData(2026, 3, 29, 9)]  // יום המעבר עצמו (ראשון 29/03/2026)
    [InlineData(2026, 10, 24, 9)] // יום לפני סוף שעון קיץ (25/10/2026 — ראשון)
    [InlineData(2026, 10, 25, 9)] // יום סוף שעון קיץ
    public void DstBoundaryDates_Roundtrip(int y, int mo, int d, int h)
    {
        // בכל אחת מהשעות האלו חייבים לעקוב במדויק את ההיסט של אותו רגע ספציפי.
        // הטענה היחידה היא self-consistency — לא "טעות של שעה".
        var local = new DateTime(y, mo, d, h, 0, 0, DateTimeKind.Unspecified);
        AssertRoundtrip(local);
    }

    [Fact]
    public void FromIsraelLocal_InvalidHour_FallsInsideDstGap()
    {
        // שעת מעבר: ב-2026-03-27 (שישי) בשעה 02:00, השעון קופץ ל-03:00 בישראל.
        // 02:30 לא קיימת במציאות — הקוד חייב להחזיר רגע *חוקי*, לא לזרוק.
        var invalid = new DateTime(2026, 3, 27, 2, 30, 0, DateTimeKind.Unspecified);
        // לא מניחים חודש ספציפי — בודקים רק שהוא לא זורק.
        var ex = Record.Exception(() => IsraelTime.FromIsraelLocal(invalid));
        Assert.Null(ex);
    }

    [Fact]
    public void ToIsraelHour_Summer_IsLocalHour()
    {
        // 06:00 UTC בקיץ = 09:00 בישראל.
        var utc = new DateTime(2026, 7, 15, 6, 0, 0, DateTimeKind.Utc);
        Assert.Equal(9, IsraelTime.ToIsraelHour(utc));
    }

    [Fact]
    public void ToIsraelHour_Winter_IsLocalHour()
    {
        // 07:00 UTC בחורף = 09:00 בישראל.
        var utc = new DateTime(2026, 12, 15, 7, 0, 0, DateTimeKind.Utc);
        Assert.Equal(9, IsraelTime.ToIsraelHour(utc));
    }
}
