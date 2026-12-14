using System.ComponentModel.DataAnnotations;
using Clips.Domain.Enums;

namespace Clips.Application.DTOs.Video;

public sealed class VideoQuery
{
    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, int.MaxValue)]
    public int PageSize { get; init; } = 20;

    [MaxLength(100)]
    public string? Search { get; init; }

    public VideoSort Sort { get; init; } = VideoSort.Newest;

    public int? GameId { get; init; }

    [MaxLength(50)]
    public string? Tag { get; init; }

    public VideoVisibility? Visibility { get; init; }
}
