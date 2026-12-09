using System.Security.Claims;
using Serilog.AspNetCore;
using Serilog.Events;

namespace Clips.Api.Logging;

public static class RequestLoggingConfiguration
{
    public static void Configure(RequestLoggingOptions options)
    {
        options.MessageTemplate =
            "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";
        options.IncludeQueryInRequestPath = false;

        options.GetLevel = (httpContext, _, exception) =>
            exception is not null
                ? LogEventLevel.Error
                : httpContext.Response.StatusCode >= 400
                    ? LogEventLevel.Warning
                    : LogEventLevel.Information;

        options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        {
            if (httpContext.User.Identity?.IsAuthenticated == true)
            {
                diagnosticContext.Set(
                    "UserId",
                    httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier));
            }
        };
    }
}
