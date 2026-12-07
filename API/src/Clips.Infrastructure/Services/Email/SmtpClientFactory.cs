using MailKit.Net.Smtp;

namespace Clips.Infrastructure.Services.Email;

public sealed class SmtpClientFactory : ISmtpClientFactory
{
    public ISmtpClient CreateClient()
    {
        return new SmtpClientAdapter(new SmtpClient());
    }
}
