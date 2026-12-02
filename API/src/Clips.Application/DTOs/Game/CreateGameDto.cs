using System.ComponentModel.DataAnnotations;

namespace Clips.Application.DTOs.Game;

public sealed class CreateGameDto
{
    [Required]
    [MaxLength(150)]
    public string Name { get; init; } = string.Empty;
}
