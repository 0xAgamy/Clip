namespace Clips.Infrastructure.Services.Email;

public interface ISmtpClientFactory
{
    ISmtpClient CreateClient();
}
