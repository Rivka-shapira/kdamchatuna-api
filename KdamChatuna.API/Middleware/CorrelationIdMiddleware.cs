namespace KdamChatuna.API.Middleware;

/// <summary>
/// מייצר מזהה ייחודי לכל בקשה (או משתמש במזהה שהגיע מה-header), ומדביק אותו:
///   1. ל-TraceIdentifier של ה-HttpContext — זה מה ש-NLog קורא דרך ${aspnet-request-correlation-id}
///   2. ל-Response header — כדי שהלקוח יראה את אותו מזהה
///   3. ל-ILogger scope — כדי שכל לוג בקשה יישא את המזהה
/// </summary>
public class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-Id";
    public const string ItemsKey = "CorrelationId";

    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers[HeaderName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlationId))
            correlationId = Guid.NewGuid().ToString("N");

        // HttpContext.TraceIdentifier הוא מה ש-NLog קורא דרך ${aspnet-request-correlation-id}
        context.TraceIdentifier = correlationId;
        context.Items[ItemsKey] = correlationId;

        // Handler — שומר על ה-header גם אם התשובה נוצרה מ-ErrorHandlingMiddleware
        var response = context.Response;
        response.OnStarting(() =>
        {
            response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (_logger.BeginScope(new Dictionary<string, object> { ["correlationId"] = correlationId }))
        {
            _logger.LogInformation("Incoming {Method} {Path}", context.Request.Method, context.Request.Path);
            await _next(context);
        }
    }
}
