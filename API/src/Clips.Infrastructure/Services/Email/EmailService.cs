using Clips.Application.Interfaces.Email;
using Clips.Application.Settings;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Clips.Infrastructure.Services.Email;

public class EmailService : IEmailService

{
    private readonly EmailSettings _emailSettings;
    public EmailService(IOptions<EmailSettings> emailSettings)
    {
        _emailSettings=emailSettings.Value;
    }
    public async Task SendEmailAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(to)) throw new ArgumentException("Recipit Email is Required");
        
        var message = new MimeMessage();

        message.From.Add(new MailboxAddress(_emailSettings.FromName,_emailSettings.FromEmail));
        message.To.Add(MailboxAddress.Parse(to));


        message.Subject=subject;
        message.Body= new TextPart("plain")
        {
            Text=body
        };


        using var smtpClient= new SmtpClient();
        var request = new SendRequest(message);

        var securityOption = !_emailSettings.EnableSsl
            ? SecureSocketOptions.None
            : _emailSettings.Port == 465
                ? SecureSocketOptions.SslOnConnect
                : SecureSocketOptions.StartTls;


   
        await smtpClient.ConnectAsync(
        _emailSettings.Host,
        _emailSettings.Port,
        securityOption,
        cancellationToken
        );
        await smtpClient.AuthenticateAsync(
            _emailSettings.Username,
            _emailSettings.Password,
            cancellationToken);


        await smtpClient.SendAsync(
            request,
            cancellationToken);
    

        await smtpClient.DisconnectAsync(
            true,
            cancellationToken);
           
        
        

        

    }
}
