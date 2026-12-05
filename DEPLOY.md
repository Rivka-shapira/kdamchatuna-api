# מדריך פריסה לענן — KdamChatuna

מדריך צעד-אחרי-צעד לפריסת המערכת לאוויר כך שהמורה תוכל לפתוח קישור ציבורי.

**ארכיטקטורת הפריסה:**

| רכיב | שירות | מה מתארח |
|---|---|---|
| מסד נתונים | **Neon** (PostgreSQL חינמי) | הסכימה + הנתונים |
| API | **Render** (Docker, חינמי) | השרת (KdamChatuna.API) |
| לקוח | **GitHub Pages** | הקבצים הסטטיים (HTML/CSS/JS) |

---

## שלב 0 — הכנה מקומית (כבר בוצע)

- ✅ `Dockerfile` — בונה את ה-API.
- ✅ `render.yaml` — הגדרת ה-Web Service.
- ✅ `appsettings.json` — CORS ניתן-להגדרה; ברירת מחדל localhost.
- ✅ `config.js` — בחירת כתובת API אוטומטית (מקומי/ענן).
- ✅ `Program.cs` — קורא `PORT`, מריץ migrations בפרודקשן, מדלג על HTTPS-redirect בפרודקשן, מאמת קונפיגורציה מוקדם.

---

## שלב 1 — מסד נתונים ב-Neon

1. היכנסי ל-<https://neon.tech> והירשמי (Google/GitHub — מה שנוח).
2. "Create project" → שם: `KdamChatuna` → אזור: הקרוב לישראל (Frankfurt/EU).
3. בדף הפרויקט → "Connection string" → העתיקי את המחרוזת.
   - היא נראית כך: `postgresql://user:pass@ep-xxx.eu-central-1.aws.neon.tech/neondb?sslmode=require`
4. **המרי לפורמט של .NET/Npgsql** (החלפי את `postgresql://` ל-key-value):
   ```
   Host=ep-xxx.eu-central-1.aws.neon.tech;Database=neondb;Username=user;Password=pass;SSL Mode=Require;Trust Server Certificate=true
   ```
   - או ב-Neon יש כפתור ".NET" שמציג את הפורמט הנכון ישירות.

---

## שלב 2 — API ב-Render

1. היכנסי ל-<https://render.com> והירשמי (GitHub).
2. "New" → "Web Service" → חברי את ריפו ה-API (`KdamChatuna`).
3. Render יזהה את `render.yaml` אוטומטית. אם לא:
   - Runtime: **Docker**
   - Dockerfile Path: `./Dockerfile`
4. **Environment Variables** (Settings → Environment) — הוסיפי:

   | Key | Value |
   |---|---|
   | `ConnectionStrings__Default` | מחרוזת החיבור מ-Neon (שלב 1) |
   | `Jwt__Key` | מפתח אקראי ≥ 32 תווים (למשל `openssl rand -base64 48`) |
   | `Jwt__Issuer` | `KdamChatuna` |
   | `Jwt__Audience` | `KdamChatunaClient` |
   | `Jwt__ExpiryMinutes` | `240` |
   | `Cors__AllowedOrigins__0` | `https://rivka-shapira.github.io` |
   | `Cors__AllowedOrigins__1` | `http://localhost:8080` |

   > שימו לב לשני קווים תחתונים (`__`) — הם מפרידים את ה-hierarchy של הקונפיגורציה.
   > מערך (CORS) מוגדר עם אינדקס: `__0`, `__1`, ...

5. Deploy. Render יבנה את ה-Docker image ויריץ. ה-migrations רצים אוטומטית בעלייה.
6. כשהשירות עולה — כתובתו תהיה `https://kdamchatuna-api.onrender.com`.
   - בדיקה: `https://kdamchatuna-api.onrender.com/api/vendors?pageSize=1` מחזיר JSON.

---

## שלב 3 — לקוח ב-GitHub Pages

1. ב-`KdamChatuna.Client/config.js` עדכני את `apiBase`:
   ```js
   apiBase: 'https://kdamchatuna-api.onrender.com/api'
   ```
2. דחפי את ריפו הלקוח ל-GitHub.
3. Settings → Pages → Source: `main` branch, `/root`.
4. הכתובת תהיה `https://rivka-shapira.github.io/<repo-name>/`.
5. בדיקה: פתחי את הקישור → ההתחברות עובדת.

---

## שלב 4 — אחרי הפריסה

- ✅ כלות/בעלות מקצוע נרשמות דרך הענן.
- המסד בענן **ריק** (אין seed בפרודקשן — לפי העיצוב).
- אם רוצים נתוני דמו בענן — הרצתי אותם ידנית (סקריפט SQL), או נרשמים ידנית.

---

## פתרון תקלות

| תסמין | סיבה | פתרון |
|---|---|---|
| Render: "Host can't be null" | `ConnectionStrings__Default` חסר | הוסיפי את משתנה הסביבה |
| Render: "Jwt:Key" error | `Jwt__Key` חסר/קצר | הוסיפי ≥32 תווים |
| הקליינט: "אין חיבור לשרת" | ה-API למטה / כתובת שגויה | בדקי `config.js` + status ב-Render |
| CORS error בדפדפן | origin לא ב-CORS | הוסיפי `Cors__AllowedOrigins__N` |
| Free tier נרדם | Render free מכבה אחרי חוסר פעילות | בכניסה ראשונה המתני ~30 שניות |

---

## סודות — אף פעם לא בקוד

- `appsettings*.json` — אין סודות (רק CORS ברירת מחדל).
- סודות מקומיים — ב-user-secrets.
- סודות ענן — במשתני סביבה של Render (לא בריפו).
- `config.js` — רק כתובת ציבורית, אין סודות.
