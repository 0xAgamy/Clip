using System.Security.Claims;
using Clips.Api.Extensions;
using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Video;
using Clips.Application.Interfaces;
using Clips.Application.models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Clips.Api.Controllers;

[Route("api/videos")]
[ApiController]
public class VideoController : ControllerBase
{
    private readonly IVideoService _videoService;

    public VideoController(IVideoService videoService)
    {
        _videoService = videoService;
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<PagedResult<VideoListItemDto>>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetFeed(
        [FromQuery] VideoQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _videoService.GetFeedAsync(query, cancellationToken);

        return result.ToActionResult();
    }

    [HttpGet("users/{userId}")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<PagedResult<VideoListItemDto>>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUserVideos(
        string userId,
        [FromQuery] VideoQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _videoService.GetUserVideosAsync(
            userId,
            query,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpGet("mine")]
    [Authorize]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<PagedResult<VideoListItemDto>>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMyVideos(
        [FromQuery] VideoQuery query,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _videoService.GetMyVideosAsync(
            userId,
            query,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpGet("{publicId:guid}")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<VideoDetailsDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        Guid publicId,
        CancellationToken cancellationToken)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        var result = await _videoService.GetByIdAsync(
            publicId,
            currentUserId,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpGet("{publicId:guid}/related")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<IReadOnlyList<VideoListItemDto>>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRelated(
        Guid publicId,
        CancellationToken cancellationToken)
    {
        var result = await _videoService.GetRelatedAsync(
            publicId,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpPost("uploads")]
    [Authorize]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<VideoUploadTicketDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> CreateUpload(
        [FromBody] CreateVideoUploadDto model,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _videoService.CreateUploadAsync(
            userId,
            model,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpPost("{publicId:guid}/complete")]
    [Authorize]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<VideoDetailsDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CompleteUpload(
        Guid publicId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _videoService.CompleteUploadAsync(
            userId,
            publicId,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpPut("{publicId:guid}")]
    [Authorize]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<VideoDetailsDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid publicId,
        [FromBody] UpdateVideoDto model,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _videoService.UpdateAsync(
            userId,
            publicId,
            model,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpPut("{publicId:guid}/thumbnail")]
    [Authorize]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<VideoDetailsDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ReplaceThumbnail(
        Guid publicId,
        IFormFile? thumbnail,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        if (thumbnail is null || thumbnail.Length == 0)
        {
            return ApiResponse
                .Fail("A thumbnail image is required.", ApiErrorType.Validation)
                .ToActionResult();
        }

        await using var stream = thumbnail.OpenReadStream();

        var result = await _videoService.ReplaceThumbnailAsync(
            userId,
            publicId,
            stream,
            thumbnail.FileName,
            thumbnail.ContentType,
            thumbnail.Length,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpDelete("{publicId:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        Guid publicId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _videoService.DeleteAsync(
            userId,
            publicId,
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
