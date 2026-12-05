# ============================================================================
# Dockerfile ל-KdamChatuna API — פריסה ל-Render (או כל PaaS שתומך ב-Docker).
# multi-stage build: שלב build מכיל את ה-SDK, שלב runtime מכיל רק את ה-ASP.NET
# runtime — image קטן ובטוח (ללא SDK, ללא מקורות, ללא compiler בפרודקשן).
# ============================================================================

# ---- שלב 1: Build ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# קודם מעתיקים את קבצי ה-csproj בלבד → restore נשמר ב-cache של Docker
# כל עוד ה-csproj לא משתנה. build חוזר מהר יותר.
COPY KdamChatuna.sln ./
COPY KdamChatuna.API/KdamChatuna.API.csproj KdamChatuna.API/
COPY KdamChatuna.Core/KdamChatuna.Core.csproj KdamChatuna.Core/
COPY KdamChatuna.Data/KdamChatuna.Data.csproj KdamChatuna.Data/
COPY KdamChatuna.Service/KdamChatuna.Service.csproj KdamChatuna.Service/
COPY KdamChatuna.Tests/KdamChatuna.Tests.csproj KdamChatuna.Tests/

RUN dotnet restore KdamChatuna.sln

# שאר הקבצים
COPY . .

# publish — output self-contained ל-runtime של linux
WORKDIR /src/KdamChatuna.API
RUN dotnet publish KdamChatuna.API.csproj -c Release -o /app/publish /p:UseAppHost=false

# ---- שלב 2: Runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Render שולח את הפורט ב-$PORT; ה-Program.cs קורא אותו.
EXPOSE 8080

COPY --from=build /app/publish .

# ה-ENTRYPOINT יאריץ את ה-API. Port נמצא ב-$PORT, וה-Program.cs מטפל בו.
ENTRYPOINT ["dotnet", "KdamChatuna.API.dll"]
