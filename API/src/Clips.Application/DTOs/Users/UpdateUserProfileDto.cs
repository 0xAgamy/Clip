using System.ComponentModel.DataAnnotations;

namespace Clips.Application.DTOs.Users;

public sealed class UpdateUserProfileDto
{
    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string DisplayName { get; init; } = string.Empty;

    [StringLength(500)]
    public string? Bio { get; init; }
}
