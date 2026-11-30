using Clips.Domain.Enums;

namespace Clips.Application.DTOs.Authentication;
public class RefreshTokenRotationResultDto
{
    public RefreshTokenRotationStatus Status { get; init; }

    public RefreshTokenResultDto? NewToken { get; init; }

    public string UserId { get; init; } = string.Empty;

    public string DeviceId { get; init; } = string.Empty;
}
