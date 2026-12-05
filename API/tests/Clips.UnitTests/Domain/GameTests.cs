using Clips.Domain.Models;
using FluentAssertions;

namespace Clips.UnitTests.Domain;

public class GameTests
{
    [Theory]
    [InlineData("Valorant", "VALORANT")]
    [InlineData("  Counter-Strike 2  ", "COUNTER-STRIKE 2")]
    [InlineData("League of Legends", "LEAGUE OF LEGENDS")]
    public void NormalizeName_TrimsAndUppercases(string value, string expected)
    {
        Game.NormalizeName(value).Should().Be(expected);
    }
}
