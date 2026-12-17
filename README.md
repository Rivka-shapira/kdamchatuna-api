# קדם חתונה — ניהול לו"ז בין האירוסין לחתונה

## תיאור המערכת

מערכת צד-שרת לניהול משימותיה ופגישותיה של כלה בתקופה שבין האירוסין לחתונה.
לכל כלה מוגדר לו"ז אישי: משימות עם משך משוער, תאריך יעד, חלק יום ושעה מועדפת.
המערכת מציגה לכלה את חלונות הזמן הפנויים שמתאימים למשימה, ומאפשרת לקבוע פגישה
מול בעלת מקצוע. בעלת מקצוע מנהלת את הסלוטים שלה, ולמנהלת המערכת הרשאת על.

הפרויקט כולל שני חלקים נפרדים:

| תיקייה | תוכן |
|---|---|
| `KdamChatuna/` | שרת — ASP.NET Core Web API (.NET 8), EF Core, PostgreSQL, JWT |
| `KdamChatuna.Client/` | לקוח — HTML/CSS/JS ללא ספריות צד-שלישי, עברית RTL |

## המשאב המוגבל והתחרות עליו

**המשאב המוגבל הוא `ServiceSlot` — חלון זמן פנוי אצל בעלת מקצוע.**
סלוט יכול להיתפס על ידי כלה אחת בלבד, בו-זמנית.

התחרות נוצרת כאשר שתי כלות לוחצות "קביעת פגישה" על אותו סלוט בהפרש של
מילישניות. שתיהן קוראות את השורה כשהיא `Available`, שתיהן עוברות את
הבדיקה העסקית, ושתיהן מנסות לשמור.

### הפתרון: Optimistic Concurrency

- לישות `ServiceSlot` מוגדר שדה `Version` מסוג `Guid`.
- ב-`AppDbContext` מוגדר `e.Property(s => s.Version).IsConcurrencyToken()`.
- `SaveChangesAsync` ב-`AppDbContext` מחליף את ה-`Version` בכל עדכון של סלוט.
- בזמן השמירה EF Core מכניס את הערך הישן של `Version` לתנאי ה-`WHERE` של
  ה-`UPDATE`. אם מישהו אחר שינה את השורה בינתיים — אפס שורות מתעדכנות,
  ו-EF Core זורק `DbUpdateConcurrencyException`.
- `BookingService` תופס את החריגה הזו באופן ספציפי ומחזיר `409 Conflict`
  עם הודעה ברורה למשתמשת, וברקע נרשם לוג ברמת `Warning`.

הבדיקה העסקית והשמירה מתבצעות באותה טרנזקציה, והקריאה משתמשת ב-`FindAsync`
(עם מעקב) ולא ב-`AsNoTracking`, כדי ש-EF Core יזכור את ה-`Version` שנקרא.

## ארכיטקטורה

```
KdamChatuna.sln
KdamChatuna.Core      // Entities, Enums, DTOs, Result, Interfaces, IsraelTime
KdamChatuna.Data      // AppDbContext, Repositories, Migrations, Seed
KdamChatuna.Service   // Business logic, Mapping, Validators
KdamChatuna.API       // Controllers, Middleware, Program.cs, NLog
KdamChatuna.Tests     // xUnit + Moq + SQLite
```

כיוון התלויות: `Core` אינו מפנה לאיש. `Data` ו-`Service` מפנים ל-`Core`.
`API` מפנה ל-`Service` ול-`Core`, ומכיר את `Data` רק לצורך רישום השירותים
ב-`Program.cs`.

## דרישות מקדימות

- .NET 8 SDK
- PostgreSQL 16
- Python 3 — רק כדי להגיש את קבצי הלקוח בסטטי (או כל שרת סטטי אחר)

## הרצה מקומית — שלב אחרי שלב

### 1. שרת

```bash
cd KdamChatuna
dotnet restore
dotnet build

dotnet user-secrets init --project KdamChatuna.API
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=KdamChatunaDb;Username=postgres;Password=<הסיסמה שלך>" --project KdamChatuna.API
dotnet user-secrets set "Jwt:Key" "<מפתח באורך 32 תווים לפחות>" --project KdamChatuna.API
dotnet user-secrets set "Jwt:Issuer" "KdamChatuna" --project KdamChatuna.API
dotnet user-secrets set "Jwt:Audience" "KdamChatunaClient" --project KdamChatuna.API
dotnet user-secrets set "Jwt:ExpiryMinutes" "240" --project KdamChatuna.API

dotnet ef database update -p KdamChatuna.Data -s KdamChatuna.API
dotnet run --project KdamChatuna.API
```

השרת מאזין ב-`http://localhost:5206` (בסביבת `Development`). בדיקה מהירה:

```bash
curl http://localhost:5206/api/tasks
# 401 Unauthorized — השרת חי, רק דורש טוקן. זו התשובה הנכונה.
```

### 2. לקוח

בחלון טרמינל נוסף:

```bash
cd KdamChatuna.Client
python -m http.server 8080
```

האתר: `http://localhost:8080/index.html`

הלקוח מזהה לבד שהוא רץ מקומית ומפנה אל ה-API המקומי. אין צורך לשנות
קונפיגורציה. לפריסה לענן — ראו `config.js`.

## פריסה לענן

המערכת מוכנה לפריסה מלאה (Neon + Render + GitHub Pages). מדריך צעד-אחרי-צעד
בקובץ [DEPLOY.md](DEPLOY.md).

## נתוני דמו

זריעת נתוני דמו היא **אופט-אין** ואינה רצה כברירת מחדל. להפעלה בסביבת פיתוח:

```bash
# Windows (PowerShell)
$env:SEED_DEMO="true"; dotnet run --project KdamChatuna.API
```

```bash
# Linux / macOS
SEED_DEMO=true dotnet run --project KdamChatuna.API
```

## תאריכים — עברי ולועזי

באתר אפשר להקליד תאריך עברי בכל שדה תאריך (`י״ד כסלו תשפ״ז`), והוא מומר
אוטומטית ללועזי. בסרגל העליון יש בחירת סגנון תצוגה: לועזי / עברי / שתי הצורות.
ההמרה נעשית בצד הלקוח (`js/hebrew-date.js`), והתאריך נשמר במסד כלועזי —
השרת, ה-DTO-ים והבדיקות אינם מושפעים.

## בדיקות

```bash
cd KdamChatuna
dotnet test
```

84 בדיקות יחידה ואינטגרציה (xUnit + Moq + SQLite), כולל מקרי קצה של אזור זמן
ישראל (שעון קיץ/חורף) ומקרי התנגשות שעות.

בדיקות מקצה-לקצה בדפדפן (Playwright) נמצאות ב-`.pw/` בשורש הפרויקט — דורשות
שרת פעיל ב-`5206` ולקוח ב-`8080`.
