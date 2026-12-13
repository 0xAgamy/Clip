using System.Security.Claims;
using Clips.Api.Extensions;
using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Engagement;
using Clips.Application.Interfaces;
using Clips.Application.models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Clips.Api.Controllers;

[Route("api/videos/{publicId:guid}")]
[ApiController]
public class VideoEngagementController : ControllerBase
{
    private readonly IVideoEngagementService _engagementService;

    public VideoEngagementController(IVideoEngagementService engagementService)
    {
        _engagementService = engagementService;
    }

    [HttpPost("like")]
    [Authorize]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<LikeResultDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Like(
        Guid publicId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _engagementService.LikeAsync(
            userId,
            publicId,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpDelete("like")]
    [Authorize]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<LikeResultDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unlike(
        Guid publicId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _engagementService.UnlikeAsync(
            userId,
            publicId,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpGet("comments")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<PagedResult<CommentDto>>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetComments(
        Guid publicId,
        [FromQuery] CommentQuery query,
        CancellationToken cancellationToken)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        var result = await _engagementService.GetCommentsAsync(
            publicId,
            currentUserId,
            query,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpPost("comments")]
    [Authorize]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<CommentDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateComment(
        Guid publicId,
        [FromBody] CreateCommentDto model,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _engagementService.CreateCommentAsync(
            userId,
            publicId,
            model,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpPut("comments/{commentId:int}")]
    [Authorize]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<CommentDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateComment(
        Guid publicId,
        int commentId,
        [FromBody] UpdateCommentDto model,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _engagementService.UpdateCommentAsync(
            userId,
            publicId,
            commentId,
            model,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpDelete("comments/{commentId:int}")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteComment(
        Guid publicId,
        int commentId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _engagementService.DeleteCommentAsync(
            userId,
            publicId,
            commentId,
            cancellationToken);

        return result.ToActionResult();
    }

    private bool TryGetUserId(out string userId)
    {
        userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        return !string.IsNullOrWhiteSpace(userId);
    }

    private IActionResult MissingUserId()
    {
        return Unauthorized(
            ApiResponse.Fail(
                "Authenticated user ID is required.",
                ApiErrorType.Unauthorized));
    }
}
