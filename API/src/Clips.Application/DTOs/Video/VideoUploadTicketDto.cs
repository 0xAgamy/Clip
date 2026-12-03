using Clips.Application.DTOs.Storage;

namespace Clips.Application.DTOs.Video;

public sealed class VideoUploadTicketDto
{
    public Guid PublicId { get; init; }

    public PresignedPostDto Video { get; init; } = null!;

    public PresignedPostDto Thumbnail { get; init; } = null!;

    public DateTime ExpiresAtUtc { get; init; }
}
