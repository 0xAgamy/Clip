using Clips.Application.Settings;
using Clips.Infrastructure.Services.Authentication;
using FluentAssertions;

namespace Clips.UnitTests.Infrastructure.Services;

public class OtpServiceTests
{
    [Fact]
    public void GenerateOtp_HasConfiguredLengthAndNumericFormat()
    {
        var service = CreateService(otpLength: 6);

        for (var i = 0; i < 25; i++)
        {
            var otp = service.GenerateOtp();

            otp.Should().HaveLength(6);
            otp.Should().MatchRegex("^[0-9]{6}$");
        }
    }

    [Fact]
    public void HashOtp_IsDeterministicForSameOtp()
    {
        var service = CreateService();

        var first = service.HashOtp("123456");
        var second = service.HashOtp("123456");
        var different = service.HashOtp("654321");

        first.Should().Be(second);
        first.Should().NotBe(different);
        first.Should().NotBe("123456");
    }

    [Fact]
    public void VerifyOtp_CorrectCode_ReturnsTrue()
    {
        var service = CreateService();
        var hash = service.HashOtp("123456");

        service.VerifyOtp("123456", hash).Should().BeTrue();
    }

    [Theory]
    [InlineData("654321")]
    [InlineData("")]
    [InlineData("not-a-code")]
    public void VerifyOtp_WrongCode_ReturnsFalse(string supplied)
    {
        var service = CreateService();
        var hash = service.HashOtp("123456");

        service.VerifyOtp(supplied, hash).Should().BeFalse();
    }

    [Fact]
    public void VerifyOtp_MalformedHash_ReturnsFalse()
    {
        var service = CreateService();

        service.VerifyOtp("123456", "not-hex").Should().BeFalse();
    }

    [Theory]
    [InlineData("", "missing")]
    [InlineData("not-base64", "Base64")]
    public void Constructor_MissingOrInvalidSecret_Throws(
        string secret,
        string expectedMessage)
    {
        var settings = CreateSettings();
        settings.OtpHashSecret = secret;

        var act = () => new OtpService(settings);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{expectedMessage}*");
    }

    [Fact]
    public void Constructor_ShortSecret_Throws()
    {
        var settings = CreateSettings();
        settings.OtpHashSecret = Convert.ToBase64String(new byte[16]);

        var act = () => new OtpService(settings);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*32 bytes*");
    }

    [Theory]
    [InlineData(3)]
    [InlineData(9)]
    public void Constructor_InvalidLength_Throws(int length)
    {
        var settings = CreateSettings();
        settings.OtpLength = length;

        var act = () => new OtpService(settings);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*between 4 and 8*");
    }

    private static OtpService CreateService(int otpLength = 6)
    {
        var settings = CreateSettings();
        settings.OtpLength = otpLength;

        return new OtpService(settings);
    }

    private static PendingRegistrationSettings CreateSettings()
    {
        return new PendingRegistrationSettings
        {
            OtpHashSecret = Convert.ToBase64String(new byte[32]),
            OtpLength = 6
        };
    }
}
