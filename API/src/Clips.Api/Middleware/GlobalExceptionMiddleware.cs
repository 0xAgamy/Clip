using System.Security.Claims;
using Clips.Application.Logging;
using Clips.Application.models;

namespace Clips.Api.Middleware;

public sealed class GlobalExceptionMiddleware
{
    private const string UnexpectedErrorMessage =
        "An unexpected error occurred. Please try again later.";

    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger)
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
            _logger.LogInformation(
                new EventId(LogEvents.RequestCancelled),
                "Request {RequestMethod} {RequestPath} was cancelled.",
                context.Request.Method,
                context.Request.Path.Value);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                new EventId(LogEvents.UnhandledException),
                ex,
                "Unhandled exception for {RequestMethod} {RequestPath} for user {UserId}.",
                context.Request.Method,
                context.Request.Path.Value,
                context.User.FindFirstValue(ClaimTypes.NameIdentifier));

            if (context.Response.HasStarted)
            {
                throw;
            }

            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/json";

            await context.Response.WriteAsJsonAsync(
                ApiResponse.Fail(UnexpectedErrorMessage));
        }
    }
}
