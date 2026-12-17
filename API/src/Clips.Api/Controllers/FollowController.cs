using System.Security.Claims;
using Clips.Api.Extensions;
using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Users;
using Clips.Application.Interfaces;
using Clips.Application.models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Clips.Api.Controllers;

[Route("api/users/{targetUserId}")]
[ApiController]
public class FollowController : ControllerBase
{
    private readonly IFollowService _followService;

    public FollowController(IFollowService followService)
    {
        _followService = followService;
    }

    [HttpPost("follow")]
    [Authorize]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<FollowResultDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Follow(
        string targetUserId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _followService.FollowAsync(
            userId,
            targetUserId,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpDelete("follow")]
    [Authorize]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<FollowResultDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unfollow(
        string targetUserId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _followService.UnfollowAsync(
            userId,
            targetUserId,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpGet("follow")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<FollowStatusDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetStatus(
        string targetUserId,
        CancellationToken cancellationToken)
    {
        var result = await _followService.GetStatusAsync(
            CurrentUserId(),
            targetUserId,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpGet("followers")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<PagedResult<FollowUserDto>>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFollowers(
        string targetUserId,
        [FromQuery] FollowQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _followService.GetFollowersAsync(
            CurrentUserId(),
            targetUserId,
            query,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpGet("following")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<PagedResult<FollowUserDto>>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFollowing(
        string targetUserId,
        [FromQuery] FollowQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _followService.GetFollowingAsync(
            CurrentUserId(),
            targetUserId,
            query,
            cancellationToken);

        return result.ToActionResult();
    }

    private bool TryGetUserId(out string userId)
    {
        userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        return !string.IsNullOrWhiteSpace(userId);
    }

    private string? CurrentUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        return string.IsNullOrWhiteSpace(userId) ? null : userId;
    }

    private IActionResult MissingUserId()
    {
        return Unauthorized(
            ApiResponse.Fail(
                "Authenticated user ID is required.",
                ApiErrorType.Unauthorized));
    }
}
