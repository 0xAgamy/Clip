using System.ComponentModel.DataAnnotations;

namespace Clips.Application.DTOs.Game;

public sealed class GameQuery
{
    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, int.MaxValue)]
    public int PageSize { get; init; } = 50;

    [MaxLength(100)]
    public string? Search { get; init; }
}
