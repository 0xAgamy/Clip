using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Video;
using Clips.Application.models;

namespace Clips.Application.Interfaces;

public interface IVideoService
{
    Task<ApiResponseGeneric<PagedResult<VideoListItemDto>>> GetFeedAsync(
        VideoQuery query,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<VideoDetailsDto>> GetByIdAsync(
        Guid publicId,
        string? currentUserId,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<PagedResult<VideoListItemDto>>> GetUserVideosAsync(
        string userId,
        VideoQuery query,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<PagedResult<VideoListItemDto>>> GetMyVideosAsync(
        string userId,
        VideoQuery query,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<IReadOnlyList<VideoListItemDto>>> GetRelatedAsync(
        Guid publicId,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<VideoUploadTicketDto>> CreateUploadAsync(
        string userId,
        CreateVideoUploadDto model,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<VideoDetailsDto>> CompleteUploadAsync(
        string userId,
        Guid publicId,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<VideoDetailsDto>> UpdateAsync(
        string userId,
        Guid publicId,
        UpdateVideoDto model,
        CancellationToken cancellationToken = default);


    Task<ApiResponseGeneric<VideoDetailsDto>> ReplaceThumbnailAsync(
        string userId,
        Guid publicId,
        Stream fileStream,
        string fileName,
        string contentType,
        long fileSize,
        CancellationToken cancellationToken = default);

    Task<ApiResponse> DeleteAsync(
        string userId,
        Guid publicId,
        CancellationToken cancellationToken = default);
}
