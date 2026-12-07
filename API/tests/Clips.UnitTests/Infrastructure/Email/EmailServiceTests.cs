using Clips.Application.Logging;
using Clips.Application.Settings;
using Clips.Infrastructure.Services.Email;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using NSubstitute;
using Serilog.Events;

namespace Clips.UnitTests.Infrastructure.Email;

public class EmailServiceTests
{
    [Fact]
    public async Task SendEmailAsync_Success_SendsMessageAndLogsMaskedRecipient()
    {
        var (service, client, logger) = CreateService();
        var cancellationToken = TestContext.Current.CancellationToken;

        await service.SendEmailAsync(
            "player@example.com",
            "Verify your email address",
            "Your code is 123456.",
            cancellationToken);

        await client.Received(1).ConnectAsync(
            "smtp.test",
            587,
            SecureSocketOptions.StartTls,
            cancellationToken);
        await client.Received(1).AuthenticateAsync(
            "smtp-user",
            "smtp-secret",
            cancellationToken);
        await client.Received(1).SendAsync(
            Arg.Is<MimeMessage>(message =>
                message.Subject == "Verify your email address" &&
                message.To.Mailboxes.Single().Address == "player@example.com" &&
                message.TextBody == "Your code is 123456."),
            cancellationToken);
        await client.Received(1).DisconnectAsync(true, cancellationToken);

        logger.Entries.ShouldContainEvent(LogEvents.EmailSent, LogLevel.Information);

        var entry = logger.Entries
            .Single(log => log.EventId.Id == LogEvents.EmailSent);
        entry.State["MaskedRecipient"].Should().Be("p***@example.com");
        entry.State["SubjectCategory"].Should().Be("EmailVerification");

        logger.Entries.ShouldNotContainSecret("player@example.com");
        logger.Entries.ShouldNotContainSecret("123456");
        logger.Entries.ShouldNotContainSecret("smtp-secret");
        logger.Entries.ShouldNotContainSecret("Your code is 123456.");
    }

    [Fact]
    public async Task SendEmailAsync_SmtpFailure_LogsErrorAndRethrows()
    {
        var (service, client, logger) = CreateService();
        var exception = new InvalidOperationException("smtp down");
        client.SendAsync(Arg.Any<MimeMessage>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(exception));

        var act = () => service.SendEmailAsync(
            "player@example.com",
            "Your CvAi password reset code",
            "Your password reset code is: 654321",
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("smtp down");

        logger.Entries.ShouldContainEvent(
            LogEvents.EmailSendFailed,
            LogLevel.Error);

        var entry = logger.Entries
            .Single(log => log.EventId.Id == LogEvents.EmailSendFailed);
        entry.Exception.Should().BeSameAs(exception);
        entry.State["MaskedRecipient"].Should().Be("p***@example.com");
        entry.State["SubjectCategory"].Should().Be("PasswordReset");

        logger.Entries.ShouldNotContainSecret("player@example.com");
        logger.Entries.ShouldNotContainSecret("654321");
        logger.Entries.ShouldNotContainSecret("smtp-secret");
    }

    [Theory]
    [InlineData(true, 465, SecureSocketOptions.SslOnConnect)]
    [InlineData(true, 587, SecureSocketOptions.StartTls)]
    [InlineData(false, 587, SecureSocketOptions.None)]
    public async Task SendEmailAsync_UsesConfiguredSecurityOption(
        bool enableSsl,
        int port,
        SecureSocketOptions expected)
    {
        var (service, client, _) = CreateService(
            CreateSettings(port, enableSsl));

        await service.SendEmailAsync(
            "player@example.com",
            "Verify your email address",
            "body",
            TestContext.Current.CancellationToken);

        await client.Received(1).ConnectAsync(
            "smtp.test",
            port,
            expected,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendEmailAsync_MissingRecipient_ThrowsArgumentException()
    {
        var (service, _, logger) = CreateService();

        var act = () => service.SendEmailAsync(
            " ",
            "Verify your email address",
            "body",
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentException>();
        logger.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task SendEmailAsync_SerilogSink_EmitsEventIdAndStructuredProperties()
    {
        var (loggerFactory, sink) = SerilogTestLoggerFactory.Create();
        var smtpFactory = Substitute.For<ISmtpClientFactory>();
        smtpFactory.CreateClient().Returns(Substitute.For<ISmtpClient>());
        var service = new EmailService(
            Options.Create(CreateSettings()),
            smtpFactory,
            loggerFactory.CreateLogger<EmailService>());

        await service.SendEmailAsync(
            "player@example.com",
            "Verify your email address",
            "body",
            TestContext.Current.CancellationToken);

        var logEvent = sink.Events
            .Should()
            .ContainSingle(log => GetEventId(log) == LogEvents.EmailSent)
            .Subject;

        logEvent.Level.Should().Be(LogEventLevel.Information);
        logEvent.Properties["MaskedRecipient"]
            .Should()
            .BeOfType<ScalarValue>()
            .Which.Value.Should().Be("p***@example.com");
        logEvent.Properties["SubjectCategory"]
            .Should()
            .BeOfType<ScalarValue>()
            .Which.Value.Should().Be("EmailVerification");
    }

    private static (EmailService Service, ISmtpClient Client, TestLogger<EmailService> Logger)
        CreateService(EmailSettings? settings = null)
    {
        var client = Substitute.For<ISmtpClient>();
        var factory = Substitute.For<ISmtpClientFactory>();
        factory.CreateClient().Returns(client);

        var logger = new TestLogger<EmailService>();
        var service = new EmailService(
            Options.Create(settings ?? CreateSettings()),
            factory,
            logger);

        return (service, client, logger);
    }

    private static EmailSettings CreateSettings(
        int port = 587,
        bool enableSsl = true)
    {
        return new EmailSettings
        {
            Host = "smtp.test",
            Port = port,
            Username = "smtp-user",
            Password = "smtp-secret",
            FromEmail = "sender@example.com",
            FromName = "Clips",
            EnableSsl = enableSsl
        };
    }

    private static int? GetEventId(LogEvent logEvent)
    {
        if (!logEvent.Properties.TryGetValue("EventId", out var value) ||
            value is not StructureValue structure)
        {
            return null;
        }

        var id = structure.Properties
            .FirstOrDefault(property => property.Name == "Id")
            ?.Value;

        return id is ScalarValue { Value: int eventId } ? eventId : null;
    }
}
