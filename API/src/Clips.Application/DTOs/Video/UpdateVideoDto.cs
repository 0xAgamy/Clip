using System.ComponentModel.DataAnnotations;
using Clips.Domain.Enums;

namespace Clips.Application.DTOs.Video;

public sealed class UpdateVideoDto
{
    [Required]
    [MaxLength(200)]
    public string Title { get; init; } = string.Empty;

    [MaxLength(5000)]
    public string? Description { get; init; }

    [EnumDataType(typeof(VideoVisibility))]
    public VideoVisibility Visibility { get; init; } = VideoVisibility.Public;

    public int? GameId { get; init; }
}
