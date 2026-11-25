using System.Text.Json;

namespace KdamChatuna.API.Middleware;

/// <summary>
/// תופס חריגה לא-מטופלת בכל נקודה ב-pipeline, רושם אותה ברמת Error,
/// ומחזיר JSON אחיד עם correlationId. כל תגובת שגיאה של ה-API נראית אותו דבר:
/// { "correlationId": "...", "message": "...", "status": 500 }
/// </summary>
public class ErrorHandlingMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorHandlingMiddleware> _logger;

    public ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // הלקוח ניתק. אין מה לכתוב — התגובה כבר לא מעניינת אף אחד.
            _logger.LogInformation("Request aborted by client. CorrelationId={CorrelationId}", GetCorrelationId(context));
        }
        catch (Exception ex)
        {
            var correlationId = GetCorrelationId(context);
            _logger.LogError(ex, "Unhandled exception. CorrelationId={CorrelationId}", correlationId);

            if (context.Response.HasStarted)
                throw;

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/json; charset=utf-8";

            var payload = JsonSerializer.Serialize(new
            {
                correlationId,
                message = "אירעה שגיאה בשרת. נסי שוב או פני לתמיכה עם קוד הבקשה.",
                status = 500
            }, JsonOptions);

            await context.Response.WriteAsync(payload);
        }
    }

    private static string GetCorrelationId(HttpContext context) =>
        context.Items[CorrelationIdMiddleware.ItemsKey]?.ToString() ?? "unknown";
}
