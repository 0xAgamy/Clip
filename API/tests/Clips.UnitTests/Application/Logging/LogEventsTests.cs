using System.Reflection;
using Clips.Application.Logging;
using FluentAssertions;

namespace Clips.UnitTests.Application.Logging;

public class LogEventsTests
{
    [Fact]
    public void EventIds_AreUnique()
    {
        GetEventIds().Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void EventIds_AreInsideApiPipelineRange()
    {
        GetEventIds().Should().NotBeEmpty().And.OnlyContain(
            id => id >= 1000 && id <= 1099);
    }

    private static int[] GetEventIds()
    {
        return typeof(LogEvents)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field =>
                field.IsLiteral &&
                !field.IsInitOnly &&
                field.FieldType == typeof(int))
            .Select(field => (int)field.GetRawConstantValue()!)
            .ToArray();
    }
}
