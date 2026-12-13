using System.ComponentModel.DataAnnotations;

namespace Clips.Application.DTOs.Engagement;

public sealed class CreateCommentDto
{
    [Required]
    [StringLength(1000, MinimumLength = 1)]
    public string Content { get; init; } = string.Empty;
}
