using System.ComponentModel.DataAnnotations;
using Clips.Domain.Enums;

namespace Clips.Application.DTOs.Video;

public sealed class CreateVideoUploadDto
{
    [Required]
    [MaxLength(200)]
    public string Title { get; init; } = string.Empty;

    [MaxLength(5000)]
    public string? Description { get; init; }

    [Required]
    [MaxLength(255)]
    public string FileName { get; init; } = string.Empty;

    [Range(typeof(long), "1", "9223372036854775807")]
    public long SizeBytes { get; init; }

    [Required]
    [MaxLength(100)]
    public string ContentType { get; init; } = string.Empty;

    [Required]
    [MaxLength(255)]
    public string ThumbnailFileName { get; init; } = string.Empty;

    [Range(typeof(long), "1", "9223372036854775807")]
    public long ThumbnailSizeBytes { get; init; }

    [Required]
    [MaxLength(100)]
    public string ThumbnailContentType { get; init; } = string.Empty;

    [EnumDataType(typeof(VideoVisibility))]
    public VideoVisibility Visibility { get; init; } = VideoVisibility.Public;

    public int? GameId { get; init; }
}
