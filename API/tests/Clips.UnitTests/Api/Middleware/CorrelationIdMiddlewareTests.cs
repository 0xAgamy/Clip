using System.Diagnostics;
using Clips.Api.Middleware;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using Serilog.Events;

namespace Clips.UnitTests.Api.Middleware;

public class CorrelationIdMiddlewareTests
{
    [Fact]
    public async Task InvokeAsync_MissingHeader_GeneratesCorrelationId()
    {
        var logger = new TestLogger<CorrelationIdMiddleware>();
        var context = new DefaultHttpContext();
        string? traceIdentifier = null;

        var middleware = new CorrelationIdMiddleware(
            ctx =>
            {
                traceIdentifier = ctx.TraceIdentifier;
                return Task.CompletedTask;
            },
            logger);

        await middleware.InvokeAsync(context);

        traceIdentifier.Should().NotBeNullOrWhiteSpace();
        context.TraceIdentifier.Should().Be(traceIdentifier);
        context.Response.Headers[CorrelationIdMiddleware.HeaderName]
            .ToString()
            .Should()
            .Be(traceIdentifier);
    }

    [Fact]
    public async Task InvokeAsync_ValidHeader_IsEchoed()
    {
        const string correlationId = "client-correlation-1";
        var logger = new TestLogger<CorrelationIdMiddleware>();
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = correlationId;
        string? observed = null;

        var middleware = new CorrelationIdMiddleware(
            ctx =>
            {
                observed = ctx.TraceIdentifier;
                return Task.CompletedTask;
            },
            logger);

        await middleware.InvokeAsync(context);

        observed.Should().Be(correlationId);
        context.TraceIdentifier.Should().Be(correlationId);
        context.Response.Headers[CorrelationIdMiddleware.HeaderName]
            .ToString()
            .Should()
            .Be(correlationId);
    }

    [Theory]
    [InlineData("bad id!")]
    [InlineData("bad/id")]
    [InlineData("")]
    public async Task InvokeAsync_InvalidHeader_IsReplaced(string header)
    {
        var logger = new TestLogger<CorrelationIdMiddleware>();
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = header;
        string? observed = null;

        var middleware = new CorrelationIdMiddleware(
            ctx =>
            {
                observed = ctx.TraceIdentifier;
                return Task.CompletedTask;
            },
            logger);

        await middleware.InvokeAsync(context);

        observed.Should().NotBeNullOrWhiteSpace().And.NotBe(header);
        context.Response.Headers[CorrelationIdMiddleware.HeaderName]
            .ToString()
            .Should()
            .Be(observed);
    }

    [Fact]
    public async Task InvokeAsync_OversizedHeader_IsReplaced()
    {
        var oversized = new string('a', 65);
        var logger = new TestLogger<CorrelationIdMiddleware>();
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = oversized;
        string? observed = null;

        var middleware = new CorrelationIdMiddleware(
            ctx =>
            {
                observed = ctx.TraceIdentifier;
                return Task.CompletedTask;
            },
            logger);

        await middleware.InvokeAsync(context);

        observed.Should().NotBeNullOrWhiteSpace().And.NotBe(oversized);
    }

    [Fact]
    public async Task InvokeAsync_MultipleHeaderValues_IsReplaced()
    {
        var logger = new TestLogger<CorrelationIdMiddleware>();
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] =
            new StringValues(["first", "second"]);
        string? observed = null;

        var middleware = new CorrelationIdMiddleware(
            ctx =>
            {
                observed = ctx.TraceIdentifier;
                return Task.CompletedTask;
            },
            logger);

        await middleware.InvokeAsync(context);

        observed.Should().NotBeNullOrWhiteSpace()
            .And.NotBe("first")
            .And.NotBe("second");
    }

    [Fact]
    public async Task InvokeAsync_OpensScopeWithCorrelationTraceAndSpan()
    {
        using var activity = new Activity("test").Start();
        var logger = new TestLogger<CorrelationIdMiddleware>();
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] =
            "scope-correlation";

        var middleware = new CorrelationIdMiddleware(
            _ =>
            {
                logger.LogInformation("Inside scope.");
                return Task.CompletedTask;
            },
            logger);

        await middleware.InvokeAsync(context);

        var entry = logger.Entries.Should().ContainSingle().Subject;
        var scope = entry.Scopes.Should().ContainSingle().Subject;

        scope["CorrelationId"].Should().Be("scope-correlation");
        scope["TraceId"].Should().Be(activity.TraceId.ToString());
        scope["SpanId"].Should().Be(activity.SpanId.ToString());
        activity.GetTagItem("correlation.id").Should().Be("scope-correlation");
    }

    [Fact]
    public async Task InvokeAsync_SerilogBackedLogger_WritesScopeProperty()
    {
        var (factory, sink) = SerilogTestLoggerFactory.Create();
        var logger = factory.CreateLogger<CorrelationIdMiddleware>();
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] =
            "serilog-correlation";

        var middleware = new CorrelationIdMiddleware(
            _ =>
            {
                logger.LogInformation("Inside scope.");
                return Task.CompletedTask;
            },
            logger);

        await middleware.InvokeAsync(context);

        var logEvent = sink.Events.Should().ContainSingle().Subject;
        var correlationId = logEvent.Properties["CorrelationId"]
            .Should()
            .BeOfType<ScalarValue>()
            .Subject;

        correlationId.Value.Should().Be("serilog-correlation");
    }
}
