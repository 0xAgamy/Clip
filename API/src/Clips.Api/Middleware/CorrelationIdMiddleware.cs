using System.Diagnostics;

namespace Clips.Api.Middleware;

public sealed class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-ID";

    private const int MaxLength = 64;

    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(
        RequestDelegate next,
        ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var activity = Activity.Current;
        var correlationId = ResolveCorrelationId(context, activity);

        context.TraceIdentifier = correlationId;
        context.Response.Headers[HeaderName] = correlationId;
        activity?.SetTag("correlation.id", correlationId);

        using (_logger.BeginScope(new Dictionary<string, object?>
               {
                   ["CorrelationId"] = correlationId,
                   ["TraceId"] = activity?.TraceId.ToString(),
                   ["SpanId"] = activity?.SpanId.ToString()
               }))
        {
            await _next(context);
        }
    }

    private static string ResolveCorrelationId(
        HttpContext context,
        Activity? activity)
    {
        if (context.Request.Headers.TryGetValue(HeaderName, out var values) &&
            values.Count == 1 &&
            IsValid(values[0]))
        {
            return values[0]!;
        }

        return activity?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");
    }

    private static bool IsValid(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > MaxLength)
        {
            return false;
        }

        foreach (var character in value)
        {
            if (!IsAllowedCharacter(character))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsAllowedCharacter(char character)
    {
        return character is >= 'A' and <= 'Z'
            or >= 'a' and <= 'z'
            or >= '0' and <= '9'
            or '.'
            or '_'
            or '-';
    }
}
