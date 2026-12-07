using System.Security.Claims;
using Clips.Api.Logging;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Serilog;
using Serilog.AspNetCore;
using Serilog.Events;

namespace Clips.UnitTests.Api.Logging;

public class RequestLoggingConfigurationTests
{
    [Fact]
    public void Configure_ExcludesQueryStringFromRequestPath()
    {
        var options = CreateOptions();

        options.IncludeQueryInRequestPath.Should().BeFalse();
    }

    [Fact]
    public void Configure_SetsStructuredCompletionTemplate()
    {
        var options = CreateOptions();

        options.MessageTemplate.Should()
            .Contain("{RequestMethod}")
            .And.Contain("{RequestPath}")
            .And.Contain("{StatusCode}")
            .And.Contain("{Elapsed");
    }

    [Theory]
    [InlineData(200, LogEventLevel.Information)]
    [InlineData(204, LogEventLevel.Information)]
    [InlineData(301, LogEventLevel.Information)]
    [InlineData(400, LogEventLevel.Warning)]
    [InlineData(404, LogEventLevel.Warning)]
    [InlineData(500, LogEventLevel.Warning)]
    public void GetLevel_MapsStatusCode(int statusCode, LogEventLevel expected)
    {
        var options = CreateOptions();
        var context = new DefaultHttpContext();
        context.Response.StatusCode = statusCode;

        options.GetLevel(context, 1.0, null)
            .Should()
            .Be(expected);
    }

    [Fact]
    public void GetLevel_ExceptionPresent_ReturnsError()
    {
        var options = CreateOptions();
        var context = new DefaultHttpContext();
        context.Response.StatusCode = StatusCodes.Status200OK;

        options.GetLevel(
                context,
                1.0,
                new InvalidOperationException("boom"))
            .Should()
            .Be(LogEventLevel.Error);
    }

    [Fact]
    public void EnrichDiagnosticContext_AuthenticatedRequest_AddsUserId()
    {
        var options = CreateOptions();
        var context = new DefaultHttpContext
        {
            User = CreateUser("user-42")
        };
        var diagnosticContext = new RecordingDiagnosticContext();

        options.EnrichDiagnosticContext!(diagnosticContext, context);

        diagnosticContext.Properties.Should().ContainKey("UserId");
        diagnosticContext.Properties["UserId"].Should().Be("user-42");
    }

    [Fact]
    public void EnrichDiagnosticContext_AnonymousRequest_DoesNotAddUserId()
    {
        var options = CreateOptions();
        var context = new DefaultHttpContext();
        var diagnosticContext = new RecordingDiagnosticContext();

        options.EnrichDiagnosticContext!(diagnosticContext, context);

        diagnosticContext.Properties.Should().BeEmpty();
    }

    private static RequestLoggingOptions CreateOptions()
    {
        var options = new RequestLoggingOptions();

        RequestLoggingConfiguration.Configure(options);

        return options;
    }

    private static ClaimsPrincipal CreateUser(string userId)
    {
        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId)],
            authenticationType: "Test");

        return new ClaimsPrincipal(identity);
    }

    private sealed class RecordingDiagnosticContext : IDiagnosticContext
    {
        public Dictionary<string, object?> Properties { get; } = [];

        public Exception? Exception { get; private set; }

        public void Set(
            string propertyName,
            object? value,
            bool destructureObjects = false)
        {
            Properties[propertyName] = value;
        }

        public void SetException(Exception exception)
        {
            Exception = exception;
        }
    }
}
