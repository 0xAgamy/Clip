using FluentAssertions;
using Microsoft.Extensions.Logging;

namespace Clips.UnitTests.TestSupport;

public static class LogAssertions
{
    public static void ShouldContainEvent(
        this IEnumerable<CapturedLog> logs,
        int eventId,
        LogLevel level)
    {
        logs.Should().Contain(
            entry => entry.EventId.Id == eventId && entry.Level == level);
    }

    public static void ShouldNotContainSecret(
        this IEnumerable<CapturedLog> logs,
        string secret)
    {
        logs.Should().NotContain(entry =>
            entry.Message.Contains(secret, StringComparison.Ordinal) ||
            entry.State.Values.Any(value => ContainsSecret(value, secret)) ||
            entry.Scopes.Any(scope =>
                scope.Values.Any(value => ContainsSecret(value, secret))));
    }

    private static bool ContainsSecret(object? value, string secret)
    {
        return value?.ToString()?.Contains(secret, StringComparison.Ordinal) == true;
    }
}
