using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Engagement;
using Clips.Application.models;

namespace Clips.Application.Interfaces;

public interface IVideoEngagementService
{
    Task<ApiResponseGeneric<LikeResultDto>> LikeAsync(
        string userId,
        Guid publicId,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<LikeResultDto>> UnlikeAsync(
        string userId,
        Guid publicId,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<PagedResult<CommentDto>>> GetCommentsAsync(
        Guid publicId,
        string? currentUserId,
        CommentQuery query,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<CommentDto>> CreateCommentAsync(
        string userId,
        Guid publicId,
        CreateCommentDto model,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<CommentDto>> UpdateCommentAsync(
        string userId,
        Guid publicId,
        int commentId,
        UpdateCommentDto model,
        CancellationToken cancellationToken = default);

    Task<ApiResponse> DeleteCommentAsync(
        string userId,
        Guid publicId,
        int commentId,
        CancellationToken cancellationToken = default);
}
