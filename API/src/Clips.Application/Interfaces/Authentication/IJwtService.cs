using Clips.Application.DTOs.Authentication;
using Clips.Domain.Models;

namespace Clips.Application.Interfaces;

public interface IJwtService
{
    Task<AccessTokenResultDto> GenerateAccessTokenAsync(
        string userId,
        string? deviceId,
        CancellationToken cancellationToken = default);
}
