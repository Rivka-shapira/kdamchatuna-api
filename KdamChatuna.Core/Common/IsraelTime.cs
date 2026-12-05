namespace KdamChatuna.Core.Common;

/// <summary>
/// המרות שעון ישראל ↔ UTC. משמש את כל השכבות.
///
/// <para>
/// בעבר היה כאן היסט קבוע של +2 שעות (מתאים לחורף בלבד). זה שגוי בקיץ: ישראל
/// עוברת לשעון קיץ (+3) מסוף מרץ עד סוף אוקטובר. התיקון הנוכחי משתמש ב-
/// <see cref="TimeZoneInfo"/> — מסד הנתונים המובנה של .NET. הוא מכיר את תאריכי
/// המעבר הרשמיים של כל שנה, כולל החריגות ההיסטוריות (למשל 2011, ערב פסח).
/// </para>
///
/// <para>
/// למה לא Intl? זה קוד C#. <c>TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem")</c>
/// זמין ב-Linux (Render), ב-Windows וב-macOS. אין כאן תלות חיצונית — חלק מ-BCL.
/// </para>
///
/// <para>
/// ערך ה-<c>DateOnly</c> שמגיע מה-API הוא תמיד "תאריך בשעון ישראל" (המשתמש בחר
/// יום בלוח השנה המקומי). אנחנו ממירים את היום הזה לשני גבולות ה-UTC שלו.
/// </para>
/// </summary>
public static class IsraelTime
{
    /// <summary>
    /// אזור הזמן של ישראל. נפתר פעם אחת, בזמן טעינת המחלקה.
    /// מנסה קודם את ה-ID של IANA ("Asia/Jerusalem") — עובד ב-Linux, ב-macOS
    /// וב-Windows 10+ (שהוסיף תמיכה ב-IANA). אם לא קיים — נופל ל-ID של Windows.
    /// </summary>
    private static readonly TimeZoneInfo Tz = ResolveIsraelTz();

    private static TimeZoneInfo ResolveIsraelTz()
    {
        // IANA name — preferred, works cross-platform.
        foreach (var id in new[] { "Asia/Jerusalem", "Israel Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException) { /* next candidate */ }
            catch (InvalidTimeZoneException) { /* next candidate */ }
        }

        // Fallback: מעבירים את Windows ID ל-IANA (או להיפך) בזמן ריצה.
        if (TimeZoneInfo.TryConvertIanaIdToWindowsId("Asia/Jerusalem", out var winId))
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(winId); }
            catch { /* ignore */ }
        }
        if (TimeZoneInfo.TryConvertWindowsIdToIanaId("Israel Standard Time", out var ianaId))
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(ianaId); }
            catch { /* ignore */ }
        }

        // אין דרך סבירה לכשול בשלב הזה; אך אם הגענו לכאן — משהו חריג.
        throw new InvalidOperationException(
            "לא נמצא אזור הזמן של ישראל — לא IANA ולא Windows ID.");
    }

    /// <summary>
    /// לוח זמנים של ישראל (כולל שעון קיץ). שימושי לבדיקות ולקוד אבחון.
    /// </summary>
    public static TimeZoneInfo Zone => Tz;

    /// <summary>DateOnly (שעון ישראל) → תחילת היום ב-UTC.</summary>
    public static DateTime StartOfDayUtc(DateOnly date) =>
        IsraelLocalToUtc(date.ToDateTime(TimeOnly.MinValue));

    /// <summary>
    /// DateOnly (שעון ישראל) → הרגע האחרון של היום ב-UTC.
    /// דיוק מיקרושנייה: PostgreSQL (timestamptz) שומר 6 ספרות, לא 7 —
    /// AddTicks(-1) היה מחזיר ערך גדול ממה שמוחזר מהמסד ובדיקות "יום מכוסה" היו נכשלות.
    /// </summary>
    public static DateTime EndOfDayUtc(DateOnly date) =>
        StartOfDayUtc(date.AddDays(1)).AddTicks(-10);

    /// <summary>UTC → DateOnly לפי שעון ישראל.</summary>
    public static DateOnly ToIsraelDate(DateTime utc) =>
        DateOnly.FromDateTime(ToIsraelLocal(utc));

    /// <summary>UTC → שעה מקומית בישראל (0–23).</summary>
    public static int ToIsraelHour(DateTime utc) => ToIsraelLocal(utc).Hour;

    /// <summary>UTC → יום בשבוע לפי שעון ישראל: 0=ראשון … 6=שבת.</summary>
    public static DayOfWeek ToIsraelDayOfWeek(DateTime utc) => ToIsraelLocal(utc).DayOfWeek;

    /// <summary>UTC → תאריך+שעה מקומיים (Kind=Unspecified) להצגה/השוואה.</summary>
    public static DateTime ToIsraelLocal(DateTime utc)
    {
        EnsureUtc(ref utc);
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, Tz);
        return DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
    }

    /// <summary>תאריך+שעה מקומיים (Kind=Unspecified) → UTC.</summary>
    public static DateTime FromIsraelLocal(DateTime localUnspecified)
    {
        var naive = DateTime.SpecifyKind(localUnspecified, DateTimeKind.Unspecified);
        // Invalid = שעה שלא קיימת (שעת "קפיצה" במעבר לשעון קיץ, פעם בשנה).
        // בחר ב-UTC של הרגע "הזול ביותר" — לפי אותה שעה לפני ההמרה, כדי לא לזרוק חריגה.
        if (Tz.IsInvalidTime(naive))
        {
            // ממירים את השעה הרבע שעה אחריה — תמיד חוקית.
            return TimeZoneInfo.ConvertTimeToUtc(naive.AddMinutes(30), Tz);
        }
        return TimeZoneInfo.ConvertTimeToUtc(naive, Tz);
    }

    /// <summary>
    /// ערך הקלט של "שעה ישראלית" (Kind=Unspecified) — עטיפה נוחה לשימוש.
    /// </summary>
    private static DateTime IsraelLocalToUtc(DateTime local) => FromIsraelLocal(local);

    private static void EnsureUtc(ref DateTime value)
    {
        if (value.Kind == DateTimeKind.Utc) return;
        if (value.Kind == DateTimeKind.Local) { value = value.ToUniversalTime(); return; }
        // Kind=Unspecified: נניח שמדובר ב-UTC — הקריאה מהמסד מחזירה timestamptz
        // אך EF Core לפעמים נותן Kind=Unspecified. שני המקרים הם UTC בפועל.
        value = DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
