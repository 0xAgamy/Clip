using Clips.Application.Interfaces.Email;

namespace Clips.UnitTests.TestSupport;

public sealed class RecordingEmailService : IEmailService
{
    public List<(string To, string Subject, string Body)> Sent { get; } = [];

    public Exception? ExceptionToThrow { get; set; }

    public Task SendEmailAsync(
        string to,
        string subject,
        string body,
        CancellationToken cancellationToken = default)
    {
        Sent.Add((to, subject, body));

        return ExceptionToThrow is null
            ? Task.CompletedTask
            : Task.FromException(ExceptionToThrow);
    }
}
