using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Clips.Infrastructure.Services.Email;

internal sealed class SmtpClientAdapter(SmtpClient client) : ISmtpClient
{
    public Task ConnectAsync(
        string host,
        int port,
        SecureSocketOptions options,
        CancellationToken cancellationToken = default)
    {
        return client.ConnectAsync(host, port, options, cancellationToken);
    }

    public Task AuthenticateAsync(
        string userName,
        string password,
        CancellationToken cancellationToken = default)
    {
        return client.AuthenticateAsync(userName, password, cancellationToken);
    }

    public Task SendAsync(
        MimeMessage message,
        CancellationToken cancellationToken = default)
    {
        return client.SendAsync(new SendRequest(message), cancellationToken);
    }

    public Task DisconnectAsync(
        bool quit,
        CancellationToken cancellationToken = default)
    {
        return client.DisconnectAsync(quit, cancellationToken);
    }

    public void Dispose()
    {
        client.Dispose();
    }
}
