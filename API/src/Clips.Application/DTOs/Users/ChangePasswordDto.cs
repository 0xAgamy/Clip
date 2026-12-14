using System.ComponentModel.DataAnnotations;

namespace Clips.Application.DTOs.Users;

public sealed class ChangePasswordDto
{
    [Required]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required]
    public string NewPassword { get; init; } = string.Empty;
}
