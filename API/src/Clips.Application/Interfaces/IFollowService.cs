using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Users;
using Clips.Application.models;

namespace Clips.Application.Interfaces;

public interface IFollowService
{
    Task<ApiResponseGeneric<FollowResultDto>> FollowAsync(
        string userId,
        string targetUserId,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<FollowResultDto>> UnfollowAsync(
        string userId,
        string targetUserId,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<FollowStatusDto>> GetStatusAsync(
        string? currentUserId,
        string targetUserId,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<PagedResult<FollowUserDto>>> GetFollowersAsync(
        string? currentUserId,
        string targetUserId,
        FollowQuery query,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<PagedResult<FollowUserDto>>> GetFollowingAsync(
        string? currentUserId,
        string targetUserId,
        FollowQuery query,
        CancellationToken cancellationToken = default);
}
