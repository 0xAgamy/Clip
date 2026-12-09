using Clips.Infrastructure.Logging;
using FluentAssertions;

namespace Clips.UnitTests.Infrastructure.Logging;

public class LogSanitizerTests
{
    [Theory]
    [InlineData("player@example.com", "p***@example.com")]
    [InlineData("a@b.com", "a***@b.com")]
    [InlineData("  player@example.com  ", "p***@example.com")]
    public void MaskEmail_MasksLocalPartAndKeepsDomain(
        string email,
        string expected)
    {
        LogSanitizer.MaskEmail(email).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    [InlineData("@example.com")]
    [InlineData("player@")]
    [InlineData("player@@example.com")]
    public void MaskEmail_HandlesMissingOrMalformedInput(string? email)
    {
        LogSanitizer.MaskEmail(email).Should().Be("***");
    }

    [Fact]
    public void ShortFingerprint_IsStableForSameInput()
    {
        var first = LogSanitizer.ShortFingerprint("device-1");
        var second = LogSanitizer.ShortFingerprint("device-1");

        first.Should().Be(second);
    }

    [Fact]
    public void ShortFingerprint_IsDifferentForDifferentInput()
    {
        LogSanitizer.ShortFingerprint("device-1").Should()
            .NotBe(LogSanitizer.ShortFingerprint("device-2"));
    }

    [Fact]
    public void ShortFingerprint_DoesNotContainRawValue()
    {
        const string value = "super-secret-device";

        LogSanitizer.ShortFingerprint(value).Should().NotContain(value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ShortFingerprint_HandlesMissingInput(string? value)
    {
        LogSanitizer.ShortFingerprint(value).Should().Be("***");
    }
}
