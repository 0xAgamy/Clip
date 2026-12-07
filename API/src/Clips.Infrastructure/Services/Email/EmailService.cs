using Clips.Application.Interfaces.Email;
using Clips.Application.Logging;
using Clips.Application.Settings;
using Clips.Infrastructure.Logging;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Clips.Infrastructure.Services.Email;

public partial class EmailService : IEmailService
{
    private readonly EmailSettings _emailSettings;
    private readonly ISmtpClientFactory _smtpClientFactory;
    private readonly ILogger<EmailService> _logger;

    public EmailService(
        IOptions<EmailSettings> emailSettings,
        ISmtpClientFactory smtpClientFactory,
        ILogger<EmailService> logger)
    {
        _emailSettings = emailSettings.Value;
        _smtpClientFactory = smtpClientFactory;
        _logger = logger;
    }

    public async Task SendEmailAsync(
        string to,
        string subject,
        string body,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(to))
        {
            throw new ArgumentException("Recipit Email is Required");
        }

        var maskedRecipient = LogSanitizer.MaskEmail(to);
        var subjectCategory = GetSubjectCategory(subject);

        LogEmailSendAttempt(_logger, maskedRecipient, subjectCategory);

        try
        {
            var message = new MimeMessage();

            message.From.Add(
                new MailboxAddress(_emailSettings.FromName, _emailSettings.FromEmail));
            message.To.Add(MailboxAddress.Parse(to));

            message.Subject = subject;
            message.Body = new TextPart("plain")
            {
                Text = body
            };

            using var smtpClient = _smtpClientFactory.CreateClient();

            var securityOption = !_emailSettings.EnableSsl
                ? SecureSocketOptions.None
                : _emailSettings.Port == 465
                    ? SecureSocketOptions.SslOnConnect
                    : SecureSocketOptions.StartTls;

            await smtpClient.ConnectAsync(
                _emailSettings.Host,
                _emailSettings.Port,
                securityOption,
                cancellationToken);
            await smtpClient.AuthenticateAsync(
                _emailSettings.Username,
                _emailSettings.Password,
                cancellationToken);

            await smtpClient.SendAsync(message, cancellationToken);

            await smtpClient.DisconnectAsync(
                true,
                cancellationToken);

            LogEmailSent(_logger, maskedRecipient, subjectCategory);
        }
        catch (Exception exception)
        {
            LogEmailSendFailed(
                _logger,
                exception,
                maskedRecipient,
                subjectCategory);
            throw;
        }
    }

    private static string GetSubjectCategory(string subject)
    {
        if (subject.Contains("password reset", StringComparison.OrdinalIgnoreCase))
        {
            return "PasswordReset";
        }

        if (subject.Contains("verification", StringComparison.OrdinalIgnoreCase) ||
            subject.Contains("verify", StringComparison.OrdinalIgnoreCase))
        {
            return "EmailVerification";
        }

        return "Other";
    }

    [LoggerMessage(
        EventId = LogEvents.EmailSendAttempt,
        Level = LogLevel.Debug,
        Message = "Sending {SubjectCategory} email to {MaskedRecipient}.")]
    private static partial void LogEmailSendAttempt(
        ILogger logger,
        string maskedRecipient,
        string subjectCategory);

    [LoggerMessage(
        EventId = LogEvents.EmailSent,
        Level = LogLevel.Information,
        Message = "Sent {SubjectCategory} email to {MaskedRecipient}.")]
    private static partial void LogEmailSent(
        ILogger logger,
        string maskedRecipient,
        string subjectCategory);

    [LoggerMessage(
        EventId = LogEvents.EmailSendFailed,
        Level = LogLevel.Error,
        Message = "Failed to send {SubjectCategory} email to {MaskedRecipient}.")]
    private static partial void LogEmailSendFailed(
        ILogger logger,
        Exception exception,
        string maskedRecipient,
        string subjectCategory);
}
