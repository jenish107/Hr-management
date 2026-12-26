using System.Diagnostics;

namespace HrManagement.Backend.Middleware;

/// <summary>
/// Adds X-Correlation-Id and logs structured request duration, warning on slow requests.
/// Never logs request bodies, tokens, or sensitive employee data.
/// </summary>
public sealed class RequestTimingMiddleware(
    RequestDelegate next,
    ILogger<RequestTimingMiddleware> logger)
{
    private const string CorrelationHeader = "X-Correlation-Id";
    private const double SlowRequestThresholdMs = 500;

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers.TryGetValue(CorrelationHeader, out var incoming) &&
                            !string.IsNullOrWhiteSpace(incoming)
            ? incoming.ToString()
            : Guid.NewGuid().ToString("N");

        context.Response.Headers[CorrelationHeader] = correlationId;
        context.TraceIdentifier = correlationId;

        var start = Stopwatch.GetTimestamp();
        try
        {
            await next(context);
        }
        finally
        {
            var elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (elapsedMs >= SlowRequestThresholdMs)
            {
                logger.LogWarning(
                    "Slow request {Method} {Path} responded {StatusCode} in {ElapsedMs:F1}ms (CorrelationId: {CorrelationId})",
                    context.Request.Method,
                    context.Request.Path,
                    context.Response.StatusCode,
                    elapsedMs,
                    correlationId);
            }
        }
    }
}

