namespace Clips.Application.DTOs.Game;

public sealed class GameDto
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string? CoverUrl { get; init; }
}
