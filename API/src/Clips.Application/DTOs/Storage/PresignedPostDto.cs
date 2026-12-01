namespace Clips.Application.DTOs.Storage;

public sealed class PresignedPostDto
{
    public string Url { get; init; } = string.Empty;

    public IReadOnlyDictionary<string, string> Fields { get; init; } =
        new Dictionary<string, string>();

    public DateTime ExpiresAtUtc { get; init; }
}
