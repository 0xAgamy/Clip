using MailKit.Security;
using MimeKit;

namespace Clips.Infrastructure.Services.Email;

public interface ISmtpClient : IDisposable
{
    Task ConnectAsync(
        string host,
        int port,
        SecureSocketOptions options,
        CancellationToken cancellationToken = default);

    Task AuthenticateAsync(
        string userName,
        string password,
        CancellationToken cancellationToken = default);

    Task SendAsync(
        MimeMessage message,
        CancellationToken cancellationToken = default);

    Task DisconnectAsync(
        bool quit,
        CancellationToken cancellationToken = default);
}
