using System.Net;
using System.Security.Claims;
using System.Text;
using Clips.Api.Logging;
using Clips.Api.Middleware;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.AspNetCore;
using Serilog.Events;

namespace Clips.UnitTests.Api.Logging;

public class RequestLoggingTests
{
    [Fact]
    public async Task Request_WritesOneCompletionEventWithCorrelationAndPath()
    {
        var (logger, sink) = SerilogTestLoggerFactory.CreateLogger();
        await using var app = await StartAppAsync(
            logger,
            app => app.MapGet("/ok", () => Results.Ok()));
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add(
            CorrelationIdMiddleware.HeaderName,
            "request-correlation");

        var response = await client.GetAsync(
            "/ok?query-secret=query-value",
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var logEvent = SingleCompletionEvent(sink);

        logEvent.Level.Should().Be(LogEventLevel.Information);
        PropertyValue(logEvent, "RequestMethod").Should().Be("GET");
        PropertyValue(logEvent, "RequestPath").Should().Be("/ok");
        PropertyValue(logEvent, "StatusCode").Should().Be(200);
        PropertyValue(logEvent, "CorrelationId").Should().Be("request-correlation");
        logEvent.RenderMessage().Should().NotContain("query-value");
    }

    [Fact]
    public async Task Request_AuthenticatedUser_LogsUserId()
    {
        var (logger, sink) = SerilogTestLoggerFactory.CreateLogger();
        await using var app = await StartAppAsync(
            logger,
            app =>
            {
                app.Use((context, next) =>
                {
                    context.User = CreateUser("user-42");
                    return next(context);
                });
                app.MapGet("/me", () => Results.Ok());
            });

        var response = await app.GetTestClient().GetAsync(
            "/me",
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        PropertyValue(SingleCompletionEvent(sink), "UserId")
            .Should()
            .Be("user-42");
    }

    [Fact]
    public async Task Request_AnonymousUser_DoesNotLogUserId()
    {
        var (logger, sink) = SerilogTestLoggerFactory.CreateLogger();
        await using var app = await StartAppAsync(
            logger,
            app => app.MapGet("/public", () => Results.Ok()));

        var response = await app.GetTestClient().GetAsync(
            "/public",
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        SingleCompletionEvent(sink).Properties.Should().NotContainKey("UserId");
    }

    [Fact]
    public async Task Request_200_IsLoggedAtInformation()
    {
        var (logger, sink) = SerilogTestLoggerFactory.CreateLogger();
        await using var app = await StartAppAsync(
            logger,
            app => app.MapGet("/ok", () => Results.Ok()));

        var response = await app.GetTestClient().GetAsync(
            "/ok",
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        SingleCompletionEvent(sink).Level.Should().Be(LogEventLevel.Information);
    }

    [Fact]
    public async Task Request_404_IsLoggedAtWarning()
    {
        var (logger, sink) = SerilogTestLoggerFactory.CreateLogger();
        await using var app = await StartAppAsync(logger);

        var response = await app.GetTestClient().GetAsync(
            "/missing",
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        SingleCompletionEvent(sink).Level.Should().Be(LogEventLevel.Warning);
    }

    [Fact]
    public async Task Request_500_IsLoggedAtWarningWithSingleErrorEvent()
    {
        var (logger, sink) = SerilogTestLoggerFactory.CreateLogger();
        await using var app = await StartAppAsync(
            logger,
            app => app.MapGet("/throw", ThrowUnhandled));

        var response = await app.GetTestClient().GetAsync(
            "/throw",
            TestContext.Current.CancellationToken);

        response.StatusCode.Should()
            .Be(HttpStatusCode.InternalServerError);
        SingleCompletionEvent(sink).Level.Should().Be(LogEventLevel.Warning);
        sink.Events.Count(logEvent => logEvent.Level == LogEventLevel.Error)
            .Should()
            .Be(1);
    }

    [Fact]
    public async Task Request_DoesNotLogBodyHeadersCookiesOrQueryValues()
    {
        var (logger, sink) = SerilogTestLoggerFactory.CreateLogger();
        await using var app = await StartAppAsync(
            logger,
            app => app.MapPost("/submit", () => Results.Ok()));
        var client = app.GetTestClient();

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/submit?query-secret=query-value");
        request.Headers.TryAddWithoutValidation("X-Secret", "header-value");
        request.Headers.TryAddWithoutValidation("Cookie", "session=cookie-value");
        request.Content = new StringContent(
            "body-value",
            Encoding.UTF8,
            "text/plain");

        var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var logEvent = SingleCompletionEvent(sink);
        var renderedMessage = logEvent.RenderMessage();
        var renderedProperties = string.Join(
            '\n',
            logEvent.Properties.Values.Select(value => value.ToString()));

        renderedMessage.Should().NotContainAny(
            "query-value",
            "header-value",
            "cookie-value",
            "body-value");
        renderedProperties.Should().NotContainAny(
            "query-value",
            "header-value",
            "cookie-value",
            "body-value");
    }

    private static async Task<WebApplication> StartAppAsync(
        Serilog.ILogger logger,
        Action<WebApplication>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddSerilog(logger);

        var app = builder.Build();

        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSerilogRequestLogging(options =>
        {
            RequestLoggingConfiguration.Configure(options);
            options.Logger = logger;
        });
        app.UseMiddleware<GlobalExceptionMiddleware>();

        configure?.Invoke(app);

        await app.StartAsync(TestContext.Current.CancellationToken);

        return app;
    }

    private static LogEvent SingleCompletionEvent(TestSink sink)
    {
        return sink.Events
            .Where(logEvent =>
                logEvent.Properties.ContainsKey("RequestMethod") &&
                logEvent.Properties.ContainsKey("RequestPath") &&
                logEvent.Properties.ContainsKey("StatusCode") &&
                logEvent.Properties.ContainsKey("Elapsed"))
            .Should()
            .ContainSingle()
            .Subject;
    }

    private static object? PropertyValue(LogEvent logEvent, string propertyName)
    {
        return logEvent.Properties[propertyName]
            .Should()
            .BeOfType<ScalarValue>()
            .Subject.Value;
    }

    private static IResult ThrowUnhandled()
    {
        throw new InvalidOperationException("boom");
    }

    private static ClaimsPrincipal CreateUser(string userId)
    {
        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId)],
            authenticationType: "Test");

        return new ClaimsPrincipal(identity);
    }
}
