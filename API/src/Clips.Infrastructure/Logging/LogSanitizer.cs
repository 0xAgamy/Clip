using System.Security.Cryptography;
using System.Text;

namespace Clips.Infrastructure.Logging;

public static class LogSanitizer
{
    private const string Redacted = "***";

    public static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return Redacted;
        }

        var trimmed = email.Trim();
        var atIndex = trimmed.IndexOf('@');

        if (atIndex <= 0 ||
            atIndex != trimmed.LastIndexOf('@') ||
            atIndex == trimmed.Length - 1)
        {
            return Redacted;
        }

        var localPart = trimmed[..atIndex];
        var domain = trimmed[(atIndex + 1)..];

        return $"{localPart[0]}***@{domain}";
    }

    public static string ShortFingerprint(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return Redacted;
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));

        return Convert.ToHexString(hash.AsSpan(0, 6)).ToLowerInvariant();
    }
}
