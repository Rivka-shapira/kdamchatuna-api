using AutoMapper;
using KdamChatuna.API.Middleware;
using KdamChatuna.Core.Interfaces;
using KdamChatuna.Core.Interfaces.Repositories;
using KdamChatuna.Core.Interfaces.Services;
using KdamChatuna.Data;
using KdamChatuna.Data.Repositories;
using KdamChatuna.Service.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using NLog.Web;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// NLog — מחליף את ה-built-in logger. הקוד ממשיך להשתמש ב-ILogger.
builder.Logging.ClearProviders();
builder.Host.UseNLog();

builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        // snake/Pascal → camelCase, כדי שהלקוח יקבל items/totalPages/remindAtUtc
        o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        // enums כשמות — "Bride" ולא 1 — קריא יותר ל-API ציבורי
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });
builder.Services.AddCors(o => o.AddPolicy("Client", p =>
    p.WithOrigins("http://localhost:8080")
     .AllowAnyHeader()
     .AllowAnyMethod()));
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "KdamChatuna API", Version = "v1" });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "הזיני: Bearer {token}",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<ITaskRepository, TaskRepository>();
builder.Services.AddScoped<ISlotRepository, SlotRepository>();
builder.Services.AddScoped<IVendorRepository, VendorRepository>();

// AutoMapper 15 דורש ILoggerFactory לבנאי MapperConfiguration (שונה מ-13).
// IMapper חסר מצב — Singleton. המפתח: sp של ה-factory, לא BuildServiceProvider.
builder.Services.AddSingleton<IMapper>(sp =>
{
    var loggerFactory = sp.GetRequiredService<ILoggerFactory>();
    var cfg = new MapperConfiguration(
        c => c.AddProfile<KdamChatuna.Service.Mapping.MappingProfile>(),
        loggerFactory);
    cfg.AssertConfigurationIsValid();
    return cfg.CreateMapper();
});
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IWeddingService, WeddingService>();
builder.Services.AddScoped<IAvailabilityService, AvailabilityService>();
builder.Services.AddScoped<ISlotService, SlotService>();

var jwtKey = builder.Configuration["Jwt:Key"]!;

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    // Seed נתוני דמו — רק בפיתוח. בענן (Production) המסד נשאר ריק,
    // ובעלות מקצוע אמיתיות נרשמות ויוצרות סלוטים דרך ה-API.
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await KdamChatuna.Data.Seed.DbSeeder.SeedAsync(db);
        app.Logger.LogInformation("Demo seed completed (Development only).");
    }
}

// סדר ה-pipeline (דרישת סעיף 10):
// 1. CorrelationId ראשון — כל לוג בהמשך יישא את המזהה, גם אם ErrorHandling נתפס
// 2. ErrorHandling עוטף את הכל — חריגה מכל נקודה נהפכת ל-JSON אחיד
// 3. CORS 4. Authentication 5. Authorization
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ErrorHandlingMiddleware>();

app.UseHttpsRedirection();
app.UseCors("Client");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

// נדרש ל-WebApplicationFactory<Program> בפרויקט הבדיקות.
// minimal-hosting מסתיר את Program כברירת מחדל; זה הופך אותה לנגישה.
public partial class Program { }