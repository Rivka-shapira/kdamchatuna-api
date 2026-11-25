namespace KdamChatuna.Core.Common;

/// <summary>
/// המרות שעון ישראל ↔ UTC. משמש את כל השכבות.
/// כרגע UTC+2 קבוע (שעון חורף). לתמיכה מלאה בשעון קיץ (UTC+3, סוף מרץ–סוף אוקטובר)
/// יש להחליף ב-TimeZoneInfo("Israel Standard Time") — מתועד ב-README.
/// </summary>
public static class IsraelTime
{
    public const int UtcOffsetHours = 2;

    /// <summary>DateOnly (שעון ישראל) → תחילת היום ב-UTC.</summary>
    public static DateTime StartOfDayUtc(DateOnly date)
    {
        var localUtc = new DateTime(date.Year, date.Month, date.Day, 0, 0, 0, DateTimeKind.Utc);
        return localUtc - TimeSpan.FromHours(UtcOffsetHours);
    }

    /// <summary>
    /// DateOnly (שעון ישראל) → הרגע האחרון של היום ב-UTC.
    /// דיוק מיקרושנייה: PostgreSQL (timestamptz) שומר 6 ספרות, לא 7 —
    /// AddTicks(-1) היה מחזיר ערך גדול ממה שמוחזר מהמסד ובדיקות "יום מכוסה" היו נכשלות.
    /// </summary>
    public static DateTime EndOfDayUtc(DateOnly date) =>
        StartOfDayUtc(date.AddDays(1)).AddTicks(-10);

    /// <summary>UTC → DateOnly לפי שעון ישראל.</summary>
    public static DateOnly ToIsraelDate(DateTime utc) =>
        DateOnly.FromDateTime(utc.AddHours(UtcOffsetHours));

    /// <summary>UTC → שעה מקומית בישראל (0–23).</summary>
    public static int ToIsraelHour(DateTime utc) => utc.AddHours(UtcOffsetHours).Hour;

    /// <summary>UTC → יום בשבוע לפי שעון ישראל: 0=ראשון … 6=שבת.</summary>
    public static DayOfWeek ToIsraelDayOfWeek(DateTime utc) => utc.AddHours(UtcOffsetHours).DayOfWeek;

    /// <summary>UTC → תאריך+שעה מקומיים (Kind=Unspecified) להצגה/השוואה.</summary>
    public static DateTime ToIsraelLocal(DateTime utc) => utc.AddHours(UtcOffsetHours);

    /// <summary>תאריך+שעה מקומיים (Kind=Unspecified) → UTC.</summary>
    public static DateTime FromIsraelLocal(DateTime localUnspecified) =>
        DateTime.SpecifyKind(localUnspecified, DateTimeKind.Utc) - TimeSpan.FromHours(UtcOffsetHours);
}
