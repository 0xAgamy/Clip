using System.Security.Claims;
using System.Text.Json;
using Clips.Api.Middleware;
using Clips.Application.Logging;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;
using Serilog.Events;

namespace Clips.UnitTests.Api.Middleware;

public class GlobalExceptionMiddlewareTests
{
    private const string UnexpectedMessage =
        "An unexpected error occurred. Please try again later.";

    [Fact]
    public async Task InvokeAsync_UnhandledException_Returns500Envelope()
    {
        var logger = new TestLogger<GlobalExceptionMiddleware>();
        var context = CreateContext();
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new InvalidOperationException("boom-secret-message"),
            logger);

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should()
            .Be(StatusCodes.Status500InternalServerError);
        context.Response.ContentType.Should().StartWith("application/json");

        var body = await ReadBodyAsync(context);

        body.GetProperty("success").GetBoolean().Should().BeFalse();
        body.GetProperty("message").GetString().Should().Be(UnexpectedMessage);
        body.GetProperty("errors").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task InvokeAsync_UnhandledException_DoesNotLeakExceptionDetails()
    {
        var logger = new TestLogger<GlobalExceptionMiddleware>();
        var context = CreateContext();
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new InvalidOperationException("boom-secret-message"),
            logger);

        await middleware.InvokeAsync(context);

        var body = await ReadBodyTextAsync(context);

        body.Should()
            .NotContain("boom-secret-message")
            .And.NotContain(nameof(InvalidOperationException))
            .And.NotContain("   at ");
    }

    [Fact]
    public async Task InvokeAsync_UnhandledException_WritesOneErrorLogWithContext()
    {
        var logger = new TestLogger<GlobalExceptionMiddleware>();
        var context = CreateContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/api/games";
        context.User = CreateUser("user-42");
        var exception = new InvalidOperationException("boom");
        var middleware = new GlobalExceptionMiddleware(_ => throw exception, logger);

        await middleware.InvokeAsync(context);

        var entry = logger.Entries.Should().ContainSingle().Subject;

        entry.Level.Should().Be(LogLevel.Error);
        entry.EventId.Id.Should().Be(LogEvents.UnhandledException);
        entry.Exception.Should().BeSameAs(exception);
        entry.State["RequestMethod"].Should().Be("POST");
        entry.State["RequestPath"].Should().Be("/api/games");
        entry.State["UserId"].Should().Be("user-42");
    }

    [Fact]
    public async Task InvokeAsync_UnhandledException_PreservesCorrelationHeaderAndScope()
    {
        const string correlationId = "exception-correlation";
        var (factory, sink) = SerilogTestLoggerFactory.Create();
        var context = CreateContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = correlationId;

        var exceptionMiddleware = new GlobalExceptionMiddleware(
            _ => throw new InvalidOperationException("boom"),
            factory.CreateLogger<GlobalExceptionMiddleware>());
        var correlationMiddleware = new CorrelationIdMiddleware(
            exceptionMiddleware.InvokeAsync,
            factory.CreateLogger<CorrelationIdMiddleware>());

        await correlationMiddleware.InvokeAsync(context);

        context.Response.StatusCode.Should()
            .Be(StatusCodes.Status500InternalServerError);
        context.Response.Headers[CorrelationIdMiddleware.HeaderName]
            .ToString()
            .Should()
            .Be(correlationId);

        var logEvent = sink.Events.Should().ContainSingle().Subject;

        logEvent.Level.Should().Be(LogEventLevel.Error);
        logEvent.Exception.Should().NotBeNull();
        logEvent.Properties["CorrelationId"]
            .Should()
            .BeOfType<ScalarValue>()
            .Which.Value.Should().Be(correlationId);
    }

    [Fact]
    public async Task InvokeAsync_ResponseStarted_RethrowsWithoutRewritingResponse()
    {
        var logger = new TestLogger<GlobalExceptionMiddleware>();
        var context = CreateContext();
        MarkResponseStarted(context);
        var exception = new InvalidOperationException("boom");
        var middleware = new GlobalExceptionMiddleware(_ => throw exception, logger);

        var act = () => middleware.InvokeAsync(context);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("boom");
        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        context.Response.Body.Length.Should().Be(0);

        var entry = logger.Entries.Should().ContainSingle().Subject;
        entry.Level.Should().Be(LogLevel.Error);
        entry.Exception.Should().BeSameAs(exception);
    }

    [Fact]
    public async Task InvokeAsync_RequestAborted_DoesNotWrite500OrLogError()
    {
        var logger = new TestLogger<GlobalExceptionMiddleware>();
        var context = CreateContext();
        using var cancellation = new CancellationTokenSource();
        context.RequestAborted = cancellation.Token;
        cancellation.Cancel();

        var middleware = new GlobalExceptionMiddleware(
            _ => throw new OperationCanceledException(context.RequestAborted),
            logger);

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        context.Response.Body.Length.Should().Be(0);

        var entry = logger.Entries.Should().ContainSingle().Subject;
        entry.Level.Should().Be(LogLevel.Information);
        entry.EventId.Id.Should().Be(LogEvents.RequestCancelled);
        entry.Exception.Should().BeNull();
        logger.Entries.Should().NotContain(log => log.Level == LogLevel.Error);
    }

    [Fact]
    public async Task InvokeAsync_OperationCancelledWithoutAbort_Returns500()
    {
        var logger = new TestLogger<GlobalExceptionMiddleware>();
        var context = CreateContext();
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new OperationCanceledException(),
            logger);

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should()
            .Be(StatusCodes.Status500InternalServerError);

        var entry = logger.Entries.Should().ContainSingle().Subject;
        entry.Level.Should().Be(LogLevel.Error);
        entry.EventId.Id.Should().Be(LogEvents.UnhandledException);
    }

    private static DefaultHttpContext CreateContext()
    {
        var context = new DefaultHttpContext
        {
            Response = { Body = new MemoryStream() }
        };

        return context;
    }

    private static ClaimsPrincipal CreateUser(string userId)
    {
        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId)],
            authenticationType: "Test");

        return new ClaimsPrincipal(identity);
    }

    private static void MarkResponseStarted(HttpContext context)
    {
        var feature = context.Features.Get<IHttpResponseFeature>()
            ?? throw new InvalidOperationException("Response feature is missing.");

        context.Features.Set<IHttpResponseFeature>(
            new StartedResponseFeature(feature));
    }

    private static async Task<JsonElement> ReadBodyAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;

        using var document = await JsonDocument.ParseAsync(context.Response.Body);

        return document.RootElement.Clone();
    }

    private static async Task<string> ReadBodyTextAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;

        using var reader = new StreamReader(context.Response.Body, leaveOpen: true);

        return await reader.ReadToEndAsync();
    }

    private sealed class StartedResponseFeature(IHttpResponseFeature inner)
        : IHttpResponseFeature
    {
        public int StatusCode
        {
            get => inner.StatusCode;
            set => inner.StatusCode = value;
        }

        public string? ReasonPhrase
        {
            get => inner.ReasonPhrase;
            set => inner.ReasonPhrase = value;
        }

        public IHeaderDictionary Headers
        {
            get => inner.Headers;
            set => inner.Headers = value;
        }

#pragma warning disable CS0618 // Required to implement IHttpResponseFeature.
        public Stream Body
        {
            get => inner.Body;
            set => inner.Body = value;
        }
#pragma warning restore CS0618

        public bool HasStarted => true;

        public void OnStarting(Func<object, Task> callback, object state)
        {
            inner.OnStarting(callback, state);
        }

        public void OnCompleted(Func<object, Task> callback, object state)
        {
            inner.OnCompleted(callback, state);
        }
    }
}
