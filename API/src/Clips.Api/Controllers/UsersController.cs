using System.Security.Claims;
using Clips.Api.Extensions;
using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Users;
using Clips.Application.Interfaces;
using Clips.Application.models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Clips.Api.Controllers;

[Route("api/users/me")]
[ApiController]
[Authorize]
public class UsersController : ControllerBase
{
    private const string DeviceIdClaim = "device_id";

    private readonly IUserService _userService;
    private readonly INotificationService _notificationService;

    public UsersController(
        IUserService userService,
        INotificationService notificationService)
    {
        _userService = userService;
        _notificationService = notificationService;
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<CurrentUserProfileDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetProfile(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _userService.GetProfileAsync(userId, cancellationToken);

        return result.ToActionResult();
    }

    [HttpPut]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<CurrentUserProfileDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateProfile(
        [FromBody] UpdateUserProfileDto model,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _userService.UpdateProfileAsync(
            userId,
            model,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpPut("avatar")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<CurrentUserProfileDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadAvatar(
        IFormFile? avatar,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        if (avatar is null || avatar.Length == 0)
        {
            return ApiResponse
                .Fail("An avatar image is required.", ApiErrorType.Validation)
                .ToActionResult();
        }

        await using var stream = avatar.OpenReadStream();

        var result = await _userService.UploadAvatarAsync(
            userId,
            stream,
            avatar.FileName,
            avatar.ContentType,
            avatar.Length,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpDelete("avatar")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<CurrentUserProfileDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAvatar(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _userService.DeleteAvatarAsync(userId, cancellationToken);

        return result.ToActionResult();
    }

    [HttpPost("change-password")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordDto model,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _userService.ChangePasswordAsync(
            userId,
            CurrentDeviceId(),
            model,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpGet("sessions")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<IReadOnlyList<UserSessionDto>>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetSessions(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _userService.GetSessionsAsync(
            userId,
            CurrentDeviceId(),
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpDelete("sessions/{deviceId}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RevokeSession(
        string deviceId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _userService.RevokeSessionAsync(
            userId,
            deviceId,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpGet("notifications")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<PagedResult<NotificationDto>>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetNotifications(
        [FromQuery] NotificationQuery query,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _notificationService.GetMineAsync(
            userId,
            query,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpGet("notifications/unread-count")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<UnreadCountDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetUnreadCount(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _notificationService.GetUnreadCountAsync(
            userId,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpPost("notifications/read-all")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MarkAllNotificationsRead(
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _notificationService.MarkAllReadAsync(
            userId,
            cancellationToken);

        return result.ToActionResult();
    }

    [HttpPost("notifications/{id:int}/read")]
    [ProducesResponseType(
        typeof(ApiResponseGeneric<NotificationDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkNotificationRead(
        int id,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return MissingUserId();
        }

        var result = await _notificationService.MarkReadAsync(
            userId,
            id,
            cancellationToken);

        return result.ToActionResult();
    }

    private bool TryGetUserId(out string userId)
    {
        userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        return !string.IsNullOrWhiteSpace(userId);
    }

    private string? CurrentDeviceId()
    {
        var deviceId = User.FindFirstValue(DeviceIdClaim);

        return string.IsNullOrWhiteSpace(deviceId) ? null : deviceId;
    }

    private IActionResult MissingUserId()
    {
        return Unauthorized(
            ApiResponse.Fail(
                "Authenticated user ID is required.",
                ApiErrorType.Unauthorized));
    }
}
