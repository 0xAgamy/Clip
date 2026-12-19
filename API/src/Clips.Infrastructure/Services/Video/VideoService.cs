using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Storage;
using Clips.Application.DTOs.Video;
using Clips.Application.Interfaces;
using Clips.Application.Logging;
using Clips.Application.models;
using Clips.Application.Settings;
using Clips.Domain.Enums;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Clips.Infrastructure.Services
{
    public partial class VideoService : IVideoService
    {
        private readonly ApplicationDbContext _context;
        private readonly IFileStorageService _storage;
        private readonly INotificationService _notifications;
        private readonly ILogger<VideoService> _logger;
        private readonly VideoSettings _settings;

        public VideoService(
            ApplicationDbContext context,
            IFileStorageService storage,
            INotificationService notifications,
            ILogger<VideoService> logger,
            IOptions<VideoSettings> videoSettings)
        {
            _context = context;
            _storage = storage;
            _notifications = notifications;
            _logger = logger;
            _settings = videoSettings.Value;
        }

        public async Task<ApiResponseGeneric<PagedResult<VideoListItemDto>>> GetFeedAsync(
            VideoQuery query,
            CancellationToken cancellationToken = default)
        {
            var result = await GetPagedVideosAsync(
                BuildVideosQuery(query, includePrivate: false),
                query,
                cancellationToken);

            return ApiResponseGeneric<PagedResult<VideoListItemDto>>.Ok(
                result,
                "Videos retrieved.");
        }

        public async Task<ApiResponseGeneric<VideoDetailsDto>> GetByIdAsync(
            Guid publicId,
            string? currentUserId,
            CancellationToken cancellationToken = default)
        {
            var video = await GetVideoWithDetailsAsync(publicId, cancellationToken);

            if (video is null)
            {
                return Fail<VideoDetailsDto>(
                    "Video not found.",
                    ApiErrorType.NotFound);
            }

            var isOwner = !string.IsNullOrWhiteSpace(currentUserId) &&
                          video.UserId == currentUserId;

            if (!isOwner &&
                (video.Status != VideoStatus.Ready ||
                 video.Visibility != VideoVisibility.Public))
            {
                LogVideoOperationRejected(
                    _logger,
                    publicId,
                    currentUserId,
                    "NotVisible");

                return Fail<VideoDetailsDto>(
                    "Video not found.",
                    ApiErrorType.NotFound);
            }

            return ApiResponseGeneric<VideoDetailsDto>.Ok(
                await BuildDetailsAsync(video, currentUserId, cancellationToken),
                "Video retrieved.");
        }

        public async Task<ApiResponseGeneric<PagedResult<VideoListItemDto>>> GetUserVideosAsync(
            string userId,
            VideoQuery query,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                LogVideoValidationRejected(
                    _logger,
                    null,
                    userId,
                    "MissingUserId");

                return Fail<PagedResult<VideoListItemDto>>(
                    "User ID is required.",
                    ApiErrorType.Validation);
            }

            var userExists = await _context.Users
                .AsNoTracking()
                .AnyAsync(user => user.Id == userId, cancellationToken);

            if (!userExists)
            {
                return Fail<PagedResult<VideoListItemDto>>(
                    "User not found.",
                    ApiErrorType.NotFound);
            }

            var result = await GetPagedVideosAsync(
                BuildVideosQuery(query, includePrivate: false)
                    .Where(video => video.UserId == userId),
                query,
                cancellationToken);

            return ApiResponseGeneric<PagedResult<VideoListItemDto>>.Ok(
                result,
                "User videos retrieved.");
        }

        public async Task<ApiResponseGeneric<PagedResult<VideoListItemDto>>> GetMyVideosAsync(
            string userId,
            VideoQuery query,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                LogVideoValidationRejected(
                    _logger,
                    null,
                    userId,
                    "MissingUserId");

                return Fail<PagedResult<VideoListItemDto>>(
                    "User ID is required.",
                    ApiErrorType.Validation);
            }

            var result = await GetPagedVideosAsync(
                BuildVideosQuery(query, includePrivate: true)
                    .Where(video => video.UserId == userId),
                query,
                cancellationToken);

            return ApiResponseGeneric<PagedResult<VideoListItemDto>>.Ok(
                result,
                "Your videos retrieved.");
        }

        public async Task<ApiResponseGeneric<IReadOnlyList<VideoListItemDto>>> GetRelatedAsync(
            Guid publicId,
            CancellationToken cancellationToken = default)
        {
            var source = await _context.Set<Video>()
                .AsNoTracking()
                .Where(video =>
                    video.PublicId == publicId &&
                    video.DeletedAt == null &&
                    video.Status == VideoStatus.Ready &&
                    video.Visibility == VideoVisibility.Public)
                .Select(video => new
                {
                    video.Id,
                    video.GameId,
                    TagIds = video.VideoTags.Select(videoTag => videoTag.TagId).ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (source is null)
            {
                return Fail<IReadOnlyList<VideoListItemDto>>(
                    "Video not found.",
                    ApiErrorType.NotFound);
            }

            if (source.GameId is null && source.TagIds.Count == 0)
            {
                return ApiResponseGeneric<IReadOnlyList<VideoListItemDto>>.Ok(
                    [],
                    "No related videos found.");
            }

            var candidates = _context.Set<Video>()
                .AsNoTracking()
                .Where(video =>
                    video.DeletedAt == null &&
                    video.Status == VideoStatus.Ready &&
                    video.Visibility == VideoVisibility.Public &&
                    video.Id != source.Id);

            if (source.GameId is int gameId && source.TagIds.Count > 0)
            {
                candidates = candidates.Where(video =>
                    video.GameId == gameId ||
                    video.VideoTags.Any(videoTag => source.TagIds.Contains(videoTag.TagId)));
            }
            else if (source.GameId is int gameOnlyId)
            {
                candidates = candidates.Where(video => video.GameId == gameOnlyId);
            }
            else
            {
                candidates = candidates.Where(video =>
                    video.VideoTags.Any(videoTag => source.TagIds.Contains(videoTag.TagId)));
            }

            var videos = await candidates
                .OrderByDescending(video => video.GameId == source.GameId)
                .ThenByDescending(video => video.CreatedAt)
                .Take(_settings.RelatedVideosLimit)
                .Include(video => video.User)
                .ToListAsync(cancellationToken);

            return ApiResponseGeneric<IReadOnlyList<VideoListItemDto>>.Ok(
                await MapVideoListItemsAsync(videos, cancellationToken),
                "Related videos retrieved.");
        }

        public async Task<ApiResponseGeneric<VideoUploadTicketDto>> CreateUploadAsync(
            string userId,
            CreateVideoUploadDto model,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                LogVideoValidationRejected(
                    _logger,
                    null,
                    userId,
                    "MissingUserId");

                return Fail<VideoUploadTicketDto>(
                    "Authenticated user is required.",
                    ApiErrorType.Unauthorized);
            }

            if (!TryNormalizeTitle(model.Title, out var title, out var titleError))
            {
                LogVideoValidationRejected(
                    _logger,
                    null,
                    userId,
                    "InvalidTitle");

                return Fail<VideoUploadTicketDto>(
                    titleError!,
                    ApiErrorType.Validation);
            }

            if (!TryNormalizeDescription(
                    model.Description,
                    out var description,
                    out var descriptionError))
            {
                LogVideoValidationRejected(
                    _logger,
                    null,
                    userId,
                    "InvalidDescription");

                return Fail<VideoUploadTicketDto>(
                    descriptionError!,
                    ApiErrorType.Validation);
            }

            if (!TryResolveContentType(
                    model.FileName,
                    _settings.VideoContentTypesByExtension,
                    out var videoContentType))
            {
                LogVideoValidationRejected(
                    _logger,
                    null,
                    userId,
                    "UnsupportedVideoExtension");

                return Fail<VideoUploadTicketDto>(
                    "Unsupported video file type.",
                    ApiErrorType.Validation);
            }

            if (!string.Equals(
                    model.ContentType?.Trim(),
                    videoContentType,
                    StringComparison.OrdinalIgnoreCase))
            {
                LogVideoValidationRejected(
                    _logger,
                    null,
                    userId,
                    "VideoContentTypeMismatch");

                return Fail<VideoUploadTicketDto>(
                    "Video content type does not match the file extension.",
                    ApiErrorType.Validation);
            }

            if (!TryResolveContentType(
                    model.ThumbnailFileName,
                    _settings.ThumbnailContentTypesByExtension,
                    out var thumbnailContentType))
            {
                LogVideoValidationRejected(
                    _logger,
                    null,
                    userId,
                    "UnsupportedThumbnailExtension");

                return Fail<VideoUploadTicketDto>(
                    "Unsupported thumbnail file type.",
                    ApiErrorType.Validation);
            }

            if (!string.Equals(
                    model.ThumbnailContentType?.Trim(),
                    thumbnailContentType,
                    StringComparison.OrdinalIgnoreCase))
            {
                LogVideoValidationRejected(
                    _logger,
                    null,
                    userId,
                    "ThumbnailContentTypeMismatch");

                return Fail<VideoUploadTicketDto>(
                    "Thumbnail content type does not match the file extension.",
                    ApiErrorType.Validation);
            }

            if (model.SizeBytes <= 0 || model.SizeBytes > _settings.MaxVideoBytes)
            {
                LogVideoValidationRejected(
                    _logger,
                    null,
                    userId,
                    "InvalidVideoSize");

                return Fail<VideoUploadTicketDto>(
                    $"Video size must be between 1 and {_settings.MaxVideoBytes} bytes.",
                    ApiErrorType.Validation);
            }

            if (model.ThumbnailSizeBytes <= 0 ||
                model.ThumbnailSizeBytes > _settings.MaxThumbnailBytes)
            {
                LogVideoValidationRejected(
                    _logger,
                    null,
                    userId,
                    "InvalidThumbnailSize");

                return Fail<VideoUploadTicketDto>(
                    $"Thumbnail size must be between 1 and {_settings.MaxThumbnailBytes} bytes.",
                    ApiErrorType.Validation);
            }

            if (!Enum.IsDefined(model.Visibility))
            {
                LogVideoValidationRejected(
                    _logger,
                    null,
                    userId,
                    "InvalidVisibility");

                return Fail<VideoUploadTicketDto>(
                    "Invalid video visibility.",
                    ApiErrorType.Validation);
            }

            if (model.GameId is int gameId &&
                !await _context.Set<Game>().AnyAsync(
                    game => game.Id == gameId,
                    cancellationToken))
            {
                LogVideoValidationRejected(
                    _logger,
                    null,
                    userId,
                    "GameNotFound");

                return Fail<VideoUploadTicketDto>(
                    "Game not found.",
                    ApiErrorType.NotFound);
            }

            var pendingUploads = await _context.Set<Video>()
                .CountAsync(
                    video => video.UserId == userId &&
                             video.Status == VideoStatus.PendingUpload &&
                             video.DeletedAt == null,
                    cancellationToken);

            if (pendingUploads >= _settings.MaxPendingUploadsPerUser)
            {
                LogVideoValidationRejected(
                    _logger,
                    null,
                    userId,
                    "PendingUploadLimitReached");

                return Fail<VideoUploadTicketDto>(
                    "You have too many pending uploads. Complete one or wait for them to expire.",
                    ApiErrorType.TooManyRequests);
            }

            var publicId = Guid.NewGuid();
            var videoKey = BuildObjectKey(userId, publicId, "original", model.FileName);
            var thumbnailKey = BuildObjectKey(userId, publicId, "thumbnail", model.ThumbnailFileName);

            var expiry = TimeSpan.FromMinutes(_settings.UploadTicketExpiryMinutes);
            var now = DateTime.UtcNow;

            PresignedPostDto videoTicket;
            PresignedPostDto thumbnailTicket;

            try
            {
                videoTicket = await _storage.CreatePresignedPostAsync(
                    videoKey,
                    videoContentType,
                    1,
                    _settings.MaxVideoBytes,
                    expiry,
                    cancellationToken);

                thumbnailTicket = await _storage.CreatePresignedPostAsync(
                    thumbnailKey,
                    thumbnailContentType,
                    1,
                    _settings.MaxThumbnailBytes,
                    expiry,
                    cancellationToken);
            }
            catch (Exception ex)
            {
                LogUploadTicketCreationFailed(_logger, ex, userId);

                return Fail<VideoUploadTicketDto>(
                    "Could not create the upload ticket. Please try again.",
                    ApiErrorType.Conflict);
            }

            var video = new Video
            {
                PublicId = publicId,
                UserId = userId,
                Title = title,
                Description = description,
                GameId = model.GameId,
                StorageKey = videoKey,
                ThumbnailKey = thumbnailKey,
                Status = VideoStatus.PendingUpload,
                Visibility = model.Visibility,
                CreatedAt = now,
                UpdatedAt = now
            };

            _context.Set<Video>().Add(video);
            await _context.SaveChangesAsync(cancellationToken);

            LogUploadTicketCreated(_logger, publicId, userId);

            return ApiResponseGeneric<VideoUploadTicketDto>.Ok(
                new VideoUploadTicketDto
                {
                    PublicId = publicId,
                    Video = videoTicket,
                    Thumbnail = thumbnailTicket,
                    ExpiresAtUtc = now.Add(expiry)
                },
                "Upload ticket created.");
        }

        public async Task<ApiResponseGeneric<VideoDetailsDto>> CompleteUploadAsync(
            string userId,
            Guid publicId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                LogVideoValidationRejected(
                    _logger,
                    publicId,
                    userId,
                    "MissingUserId");

                return Fail<VideoDetailsDto>(
                    "Authenticated user is required.",
                    ApiErrorType.Unauthorized);
            }

            var video = await _context.Set<Video>()
                .Include(item => item.User)
                .Include(item => item.Game)
                .Include(item => item.VideoTags)
                    .ThenInclude(videoTag => videoTag.Tag)
                .FirstOrDefaultAsync(
                    item => item.PublicId == publicId && item.DeletedAt == null,
                    cancellationToken);

            if (video is null || video.UserId != userId)
            {
                LogVideoOperationRejected(
                    _logger,
                    publicId,
                    userId,
                    video is null ? "NotFound" : "NotOwner");

                return Fail<VideoDetailsDto>(
                    "Video not found.",
                    ApiErrorType.NotFound);
            }

            if (video.Status == VideoStatus.Ready)
            {
                return ApiResponseGeneric<VideoDetailsDto>.Ok(
                    await BuildDetailsAsync(video, userId, cancellationToken),
                    "Video upload was already completed.");
            }

            if (video.Status != VideoStatus.PendingUpload)
            {
                LogVideoOperationRejected(
                    _logger,
                    publicId,
                    userId,
                    "NotPendingUpload");

                return Fail<VideoDetailsDto>(
                    "Video is not awaiting upload completion.",
                    ApiErrorType.Conflict);
            }

            if (!TryResolveContentType(
                    video.StorageKey,
                    _settings.VideoContentTypesByExtension,
                    out var expectedVideoContentType) ||
                string.IsNullOrWhiteSpace(video.ThumbnailKey) ||
                !TryResolveContentType(
                    video.ThumbnailKey,
                    _settings.ThumbnailContentTypesByExtension,
                    out var expectedThumbnailContentType))
            {
                LogVideoStorageKeysInvalid(_logger, publicId);

                return Fail<VideoDetailsDto>(
                    "Video upload configuration is invalid.",
                    ApiErrorType.Conflict);
            }

            var videoMetadataTask = _storage.GetObjectMetadataAsync(
                video.StorageKey,
                cancellationToken);
            var thumbnailMetadataTask = _storage.GetObjectMetadataAsync(
                video.ThumbnailKey,
                cancellationToken);

            await Task.WhenAll(videoMetadataTask, thumbnailMetadataTask);

            var videoMetadata = await videoMetadataTask;
            var thumbnailMetadata = await thumbnailMetadataTask;

            if (videoMetadata is null || thumbnailMetadata is null)
            {
                LogVideoUploadFilesMissing(_logger, publicId, userId);

                return Fail<VideoDetailsDto>(
                    "Uploaded files were not found. Please upload them and try again.",
                    ApiErrorType.Conflict);
            }

            if (!ContentTypeMatches(videoMetadata.ContentType, expectedVideoContentType) ||
                !ContentTypeMatches(thumbnailMetadata.ContentType, expectedThumbnailContentType))
            {
                LogVideoContentTypeMismatch(_logger, publicId);

                return Fail<VideoDetailsDto>(
                    "Uploaded file type does not match the requested type.",
                    ApiErrorType.Conflict);
            }

            if (videoMetadata.SizeBytes <= 0 ||
                videoMetadata.SizeBytes > _settings.MaxVideoBytes)
            {
                LogVideoUploadSizeInvalid(_logger, "Video", publicId, userId);

                return Fail<VideoDetailsDto>(
                    "Uploaded video size is invalid.",
                    ApiErrorType.Conflict);
            }

            if (thumbnailMetadata.SizeBytes <= 0 ||
                thumbnailMetadata.SizeBytes > _settings.MaxThumbnailBytes)
            {
                LogVideoUploadSizeInvalid(_logger, "Thumbnail", publicId, userId);

                return Fail<VideoDetailsDto>(
                    "Uploaded thumbnail size is invalid.",
                    ApiErrorType.Conflict);
            }

            video.SizeBytes = videoMetadata.SizeBytes;
            video.Status = VideoStatus.Ready;
            video.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);

            LogUploadCompleted(_logger, publicId, userId);

            if (video.Visibility == VideoVisibility.Public)
            {
                await _notifications.NotifyVideoPublishedAsync(
                    video.Id,
                    video.PublicId,
                    video.UserId,
                    video.Title,
                    cancellationToken);
            }

            return ApiResponseGeneric<VideoDetailsDto>.Ok(
                await BuildDetailsAsync(video, userId, cancellationToken),
                "Video upload completed.");
        }

        public async Task<ApiResponseGeneric<VideoDetailsDto>> UpdateAsync(
            string userId,
            Guid publicId,
            UpdateVideoDto model,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                LogVideoValidationRejected(
                    _logger,
                    publicId,
                    userId,
                    "MissingUserId");

                return Fail<VideoDetailsDto>(
                    "Authenticated user is required.",
                    ApiErrorType.Unauthorized);
            }

            var video = await _context.Set<Video>()
                .Include(item => item.User)
                .Include(item => item.Game)
                .Include(item => item.VideoTags)
                    .ThenInclude(videoTag => videoTag.Tag)
                .FirstOrDefaultAsync(
                    item => item.PublicId == publicId && item.DeletedAt == null,
                    cancellationToken);

            if (video is null || video.UserId != userId)
            {
                LogVideoOperationRejected(
                    _logger,
                    publicId,
                    userId,
                    video is null ? "NotFound" : "NotOwner");

                return Fail<VideoDetailsDto>(
                    "Video not found.",
                    ApiErrorType.NotFound);
            }

            if (!TryNormalizeTitle(model.Title, out var title, out var titleError))
            {
                LogVideoValidationRejected(
                    _logger,
                    publicId,
                    userId,
                    "InvalidTitle");

                return Fail<VideoDetailsDto>(
                    titleError!,
                    ApiErrorType.Validation);
            }

            if (!TryNormalizeDescription(
                    model.Description,
                    out var description,
                    out var descriptionError))
            {
                LogVideoValidationRejected(
                    _logger,
                    publicId,
                    userId,
                    "InvalidDescription");

                return Fail<VideoDetailsDto>(
                    descriptionError!,
                    ApiErrorType.Validation);
            }

            if (!Enum.IsDefined(model.Visibility))
            {
                LogVideoValidationRejected(
                    _logger,
                    publicId,
                    userId,
                    "InvalidVisibility");

                return Fail<VideoDetailsDto>(
                    "Invalid video visibility.",
                    ApiErrorType.Validation);
            }

            if (model.GameId is int gameId &&
                !await _context.Set<Game>().AnyAsync(
                    game => game.Id == gameId,
                    cancellationToken))
            {
                LogVideoValidationRejected(
                    _logger,
                    publicId,
                    userId,
                    "GameNotFound");

                return Fail<VideoDetailsDto>(
                    "Game not found.",
                    ApiErrorType.NotFound);
            }

            var previousVisibility = video.Visibility;

            video.Title = title;
            video.Description = description;
            video.Visibility = model.Visibility;
            video.GameId = model.GameId;
            video.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);

            LogVideoUpdated(_logger, publicId, userId);

            if (previousVisibility == VideoVisibility.Private &&
                model.Visibility == VideoVisibility.Public &&
                video.Status == VideoStatus.Ready)
            {
                await _notifications.NotifyVideoPublishedAsync(
                    video.Id,
                    video.PublicId,
                    video.UserId,
                    video.Title,
                    cancellationToken);
            }

            return ApiResponseGeneric<VideoDetailsDto>.Ok(
                await BuildDetailsAsync(video, userId, cancellationToken),
                "Video updated.");
        }

        public async Task<ApiResponseGeneric<VideoDetailsDto>> ReplaceThumbnailAsync(
            string userId,
            Guid publicId,
            Stream fileStream,
            string fileName,
            string contentType,
            long fileSize,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                LogVideoValidationRejected(
                    _logger,
                    publicId,
                    userId,
                    "MissingUserId");

                return Fail<VideoDetailsDto>(
                    "Authenticated user is required.",
                    ApiErrorType.Unauthorized);
            }

            var video = await _context.Set<Video>()
                .Include(item => item.User)
                .Include(item => item.Game)
                .Include(item => item.VideoTags)
                    .ThenInclude(videoTag => videoTag.Tag)
                .FirstOrDefaultAsync(
                    item => item.PublicId == publicId && item.DeletedAt == null,
                    cancellationToken);

            if (video is null || video.UserId != userId)
            {
                LogVideoOperationRejected(
                    _logger,
                    publicId,
                    userId,
                    video is null ? "NotFound" : "NotOwner");

                return Fail<VideoDetailsDto>(
                    "Video not found.",
                    ApiErrorType.NotFound);
            }

            if (!TryResolveContentType(
                    fileName,
                    _settings.ThumbnailContentTypesByExtension,
                    out var expectedContentType))
            {
                LogVideoValidationRejected(
                    _logger,
                    publicId,
                    userId,
                    "UnsupportedThumbnailExtension");

                return Fail<VideoDetailsDto>(
                    "Unsupported thumbnail file type.",
                    ApiErrorType.Validation);
            }

            if (!ContentTypeMatches(contentType, expectedContentType))
            {
                LogVideoValidationRejected(
                    _logger,
                    publicId,
                    userId,
                    "ThumbnailContentTypeMismatch");

                return Fail<VideoDetailsDto>(
                    "Thumbnail content type does not match the file extension.",
                    ApiErrorType.Validation);
            }

            if (fileSize <= 0 || fileSize > _settings.MaxThumbnailBytes)
            {
                LogVideoValidationRejected(
                    _logger,
                    publicId,
                    userId,
                    "InvalidThumbnailSize");

                return Fail<VideoDetailsDto>(
                    $"Thumbnail size must be between 1 and {_settings.MaxThumbnailBytes} bytes.",
                    ApiErrorType.Validation);
            }

            var previousThumbnailKey = video.ThumbnailKey;
            var newThumbnailKey = await _storage.UploadAsync(
                fileStream,
                fileName,
                expectedContentType,
                "thumbnails",
                cancellationToken);

            video.ThumbnailKey = newThumbnailKey;
            video.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);

            LogVideoThumbnailUpdated(_logger, publicId, userId);

            if (!string.IsNullOrWhiteSpace(previousThumbnailKey) &&
                previousThumbnailKey != newThumbnailKey)
            {
                await TryDeleteStorageObjectAsync(previousThumbnailKey, publicId);
            }

            return ApiResponseGeneric<VideoDetailsDto>.Ok(
                await BuildDetailsAsync(video, userId, cancellationToken),
                "Thumbnail updated.");
        }

        public async Task<ApiResponse> DeleteAsync(
            string userId,
            Guid publicId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                LogVideoValidationRejected(
                    _logger,
                    publicId,
                    userId,
                    "MissingUserId");

                return ApiResponse.Fail(
                    "Authenticated user is required.",
                    ApiErrorType.Unauthorized);
            }

            var video = await _context.Set<Video>()
                .FirstOrDefaultAsync(
                    item => item.PublicId == publicId && item.DeletedAt == null,
                    cancellationToken);

            if (video is null || video.UserId != userId)
            {
                LogVideoOperationRejected(
                    _logger,
                    publicId,
                    userId,
                    video is null ? "NotFound" : "NotOwner");

                return ApiResponse.Fail(
                    "Video not found.",
                    ApiErrorType.NotFound);
            }

            var now = DateTime.UtcNow;
            video.DeletedAt = now;
            video.UpdatedAt = now;

            await _context.SaveChangesAsync(cancellationToken);

            LogVideoSoftDeleted(_logger, publicId, userId);

            var storageKeys = new[]
                {
                    video.StorageKey,
                    video.ThumbnailKey,
                    video.PreviewKey
                }
                .Where(key => !string.IsNullOrWhiteSpace(key))
                .Distinct(StringComparer.Ordinal);

            foreach (var storageKey in storageKeys)
            {
                await TryDeleteStorageObjectAsync(storageKey!, publicId);
            }

            return ApiResponse.Ok("Video deleted.");
        }

        private async Task TryDeleteStorageObjectAsync(
            string objectKey,
            Guid publicId)
        {
            try
            {
                await _storage.DeleteAsync(objectKey, CancellationToken.None);
            }
            catch (Exception ex)
            {
                LogVideoStorageCleanupFailed(
                    _logger,
                    ex,
                    objectKey,
                    publicId);
            }
        }

        private IQueryable<Video> BuildVideosQuery(VideoQuery query, bool includePrivate)
        {
            var videos = _context.Set<Video>()
                .AsNoTracking()
                .Where(video =>
                    video.DeletedAt == null &&
                    video.Status == VideoStatus.Ready &&
                    (includePrivate || video.Visibility == VideoVisibility.Public));

            if (query.Visibility is { } visibility)
            {
                videos = videos.Where(video => video.Visibility == visibility);
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var pattern = $"%{query.Search.Trim()}%";
                videos = videos.Where(video => EF.Functions.ILike(video.Title, pattern));
            }

            if (query.GameId is int gameId)
            {
                videos = videos.Where(video => video.GameId == gameId);
            }

            if (!string.IsNullOrWhiteSpace(query.Tag))
            {
                var tag = query.Tag.Trim();
                videos = videos.Where(video =>
                    video.VideoTags.Any(videoTag => EF.Functions.ILike(videoTag.Tag.Name, tag)));
            }

            return videos;
        }

        private async Task<PagedResult<VideoListItemDto>> GetPagedVideosAsync(
            IQueryable<Video> videos,
            VideoQuery query,
            CancellationToken cancellationToken)
        {
            var page = query.Page < 1 ? 1 : query.Page;
            var pageSize = query.PageSize <= 0
                ? _settings.DefaultPageSize
                : Math.Min(query.PageSize, _settings.MaxPageSize);

            var totalCount = await videos.CountAsync(cancellationToken);

            var videosPage = await ApplySort(videos, query.Sort)
                .Include(video => video.User)
                .Skip((int)Math.Min((long)(page - 1) * pageSize, int.MaxValue))
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return new PagedResult<VideoListItemDto>
            {
                Items = await MapVideoListItemsAsync(videosPage, cancellationToken),
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        private Task<Video?> GetVideoWithDetailsAsync(
            Guid publicId,
            CancellationToken cancellationToken)
        {
            return _context.Set<Video>()
                .AsNoTracking()
                .Include(video => video.User)
                .Include(video => video.Game)
                .Include(video => video.VideoTags)
                    .ThenInclude(videoTag => videoTag.Tag)
                .FirstOrDefaultAsync(
                    video => video.PublicId == publicId && video.DeletedAt == null,
                    cancellationToken);
        }

        private async Task<VideoDetailsDto> BuildDetailsAsync(
            Video video,
            string? currentUserId,
            CancellationToken cancellationToken)
        {
            var likedByMe = !string.IsNullOrWhiteSpace(currentUserId) &&
                            await _context.Set<Like>()
                                .AsNoTracking()
                                .AnyAsync(
                                    like => like.VideoId == video.Id &&
                                            like.UserId == currentUserId,
                                    cancellationToken);
            var followedByMe = !string.IsNullOrWhiteSpace(currentUserId) &&
                               await _context.Set<Follow>()
                                   .AsNoTracking()
                                   .AnyAsync(
                                       follow => follow.FollowerId == currentUserId &&
                                                 follow.FollowingId == video.UserId,
                                       cancellationToken);
            var ownerFollowerCount = await _context.Set<Follow>()
                .AsNoTracking()
                .CountAsync(
                    follow => follow.FollowingId == video.UserId,
                    cancellationToken);
            var videoUrl = await _storage.GetPresignedUrlAsync(
                video.StorageKey,
                cancellationToken);

            var thumbnailUrl = string.IsNullOrWhiteSpace(video.ThumbnailKey)
                ? string.Empty
                : await _storage.GetPresignedUrlAsync(
                    video.ThumbnailKey,
                    cancellationToken);

            var previewUrl = string.IsNullOrWhiteSpace(video.PreviewKey)
                ? null
                : await _storage.GetPresignedUrlAsync(
                    video.PreviewKey,
                    cancellationToken);

            return new VideoDetailsDto
            {
                PublicId = video.PublicId,
                Title = video.Title,
                Description = video.Description,
                VideoUrl = videoUrl,
                ThumbnailUrl = thumbnailUrl,
                PreviewUrl = previewUrl,
                DurationSeconds = video.DurationSeconds,
                SizeBytes = video.SizeBytes,
                Status = video.Status,
                Visibility = video.Visibility,
                ViewCount = video.ViewCount,
                LikeCount = video.LikeCount,
                LikedByMe = likedByMe,
                CommentCount = video.CommentCount,
                CreatedAt = video.CreatedAt,
                UpdatedAt = video.UpdatedAt,
                Owner = new VideoOwnerDto
                {
                    UserId = video.UserId,
                    DisplayName = video.User.DisplayName,
                    ProfileImageUrl = string.IsNullOrWhiteSpace(video.User.AvatarKey)
                        ? null
                        : await _storage.GetPresignedUrlAsync(
                            video.User.AvatarKey,
                            cancellationToken),
                    FollowedByMe = followedByMe,
                    FollowerCount = ownerFollowerCount
                },
                Game = video.Game is null
                    ? null
                    : new VideoGameDto
                    {
                        Id = video.Game.Id,
                        Name = video.Game.Name
                    },
                Tags = video.VideoTags
                    .Select(videoTag => new VideoTagDto
                    {
                        Id = videoTag.Tag.Id,
                        Name = videoTag.Tag.Name
                    })
                    .OrderBy(tag => tag.Name)
                    .ToList()
            };
        }

        private async Task<IReadOnlyList<VideoListItemDto>> MapVideoListItemsAsync(
            IReadOnlyList<Video> videos,
            CancellationToken cancellationToken)
        {
            var items = new List<VideoListItemDto>(videos.Count);

            foreach (var video in videos)
            {
                items.Add(new VideoListItemDto
                {
                    PublicId = video.PublicId,
                    Title = video.Title,
                    ThumbnailUrl = string.IsNullOrWhiteSpace(video.ThumbnailKey)
                        ? string.Empty
                        : await _storage.GetPresignedUrlAsync(
                            video.ThumbnailKey,
                            cancellationToken),
                    DurationSeconds = video.DurationSeconds,
                    ViewCount = video.ViewCount,
                    LikeCount = video.LikeCount,
                    CommentCount = video.CommentCount,
                    CreatedAt = video.CreatedAt,
                    Visibility = video.Visibility,
                    OwnerDisplayName = video.User.DisplayName,
                    OwnerProfileImageUrl = string.IsNullOrWhiteSpace(video.User.AvatarKey)
                        ? null
                        : await _storage.GetPresignedUrlAsync(
                            video.User.AvatarKey,
                            cancellationToken)
                });
            }

            return items;
        }

        private static IQueryable<Video> ApplySort(
            IQueryable<Video> videos,
            VideoSort sort)
        {
            return sort switch
            {
                VideoSort.Oldest => videos
                    .OrderBy(video => video.CreatedAt)
                    .ThenBy(video => video.Id),
                VideoSort.MostViewed => videos
                    .OrderByDescending(video => video.ViewCount)
                    .ThenByDescending(video => video.CreatedAt),
                VideoSort.MostLiked => videos
                    .OrderByDescending(video => video.LikeCount)
                    .ThenByDescending(video => video.CreatedAt),
                _ => videos
                    .OrderByDescending(video => video.CreatedAt)
                    .ThenByDescending(video => video.Id)
            };
        }

        private static ApiResponseGeneric<T> Fail<T>(
            string message,
            ApiErrorType errorType)
        {
            return ApiResponseGeneric<T>.Fail(message, errorType);
        }

        private static bool TryNormalizeTitle(
            string? value,
            out string title,
            out string? error)
        {
            title = value?.Trim() ?? string.Empty;

            if (title.Length == 0)
            {
                error = "Title is required.";
                return false;
            }

            if (title.Length > 200)
            {
                error = "Title must be 200 characters or fewer.";
                return false;
            }

            error = null;
            return true;
        }

        private static bool TryNormalizeDescription(
            string? value,
            out string? description,
            out string? error)
        {
            description = string.IsNullOrWhiteSpace(value) ? null : value.Trim();

            if (description is { Length: > 5000 })
            {
                error = "Description must be 5000 characters or fewer.";
                return false;
            }

            error = null;
            return true;
        }

        private static bool TryResolveContentType(
            string fileName,
            IReadOnlyDictionary<string, string> contentTypesByExtension,
            out string contentType)
        {
            contentType = string.Empty;

            if (string.IsNullOrWhiteSpace(fileName))
            {
                return false;
            }

            var extension = Path.GetExtension(fileName).ToLowerInvariant();

            if (!contentTypesByExtension.TryGetValue(extension, out var resolvedContentType) ||
                string.IsNullOrWhiteSpace(resolvedContentType))
            {
                return false;
            }

            contentType = resolvedContentType;
            return true;
        }

        private static bool ContentTypeMatches(
            string? actualContentType,
            string expectedContentType)
        {
            if (string.IsNullOrWhiteSpace(actualContentType))
            {
                return false;
            }

            var separatorIndex = actualContentType.IndexOf(';');
            var normalized = (separatorIndex >= 0
                    ? actualContentType[..separatorIndex]
                    : actualContentType)
                .Trim();

            return string.Equals(
                normalized,
                expectedContentType,
                StringComparison.OrdinalIgnoreCase);
        }

        private static string BuildObjectKey(
            string userId,
            Guid publicId,
            string name,
            string originalFileName)
        {
            var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
            return $"videos/{userId}/{publicId:N}/{name}{extension}";
        }

        [LoggerMessage(
            EventId = LogEvents.UploadTicketCreated,
            Level = LogLevel.Information,
            Message = "Created pending video {PublicId} for user {UserId}.")]
        private static partial void LogUploadTicketCreated(
            ILogger logger,
            Guid publicId,
            string userId);

        [LoggerMessage(
            EventId = LogEvents.UploadTicketCreationFailed,
            Level = LogLevel.Error,
            Message = "Failed to create upload tickets for user {UserId}.")]
        private static partial void LogUploadTicketCreationFailed(
            ILogger logger,
            Exception exception,
            string userId);

        [LoggerMessage(
            EventId = LogEvents.UploadCompleted,
            Level = LogLevel.Information,
            Message = "Completed upload for video {PublicId} owned by {UserId}.")]
        private static partial void LogUploadCompleted(
            ILogger logger,
            Guid publicId,
            string userId);

        [LoggerMessage(
            EventId = LogEvents.VideoUpdated,
            Level = LogLevel.Information,
            Message = "Updated video {PublicId} owned by {UserId}.")]
        private static partial void LogVideoUpdated(
            ILogger logger,
            Guid publicId,
            string userId);

        [LoggerMessage(
            EventId = LogEvents.VideoThumbnailUpdated,
            Level = LogLevel.Information,
            Message = "Updated thumbnail for video {PublicId} owned by {UserId}.")]
        private static partial void LogVideoThumbnailUpdated(
            ILogger logger,
            Guid publicId,
            string userId);

        [LoggerMessage(
            EventId = LogEvents.VideoSoftDeleted,
            Level = LogLevel.Information,
            Message = "Soft-deleted video {PublicId} owned by {UserId}.")]
        private static partial void LogVideoSoftDeleted(
            ILogger logger,
            Guid publicId,
            string userId);

        [LoggerMessage(
            EventId = LogEvents.VideoStorageKeysInvalid,
            Level = LogLevel.Error,
            Message = "Video {PublicId} has storage keys without a configured content type.")]
        private static partial void LogVideoStorageKeysInvalid(
            ILogger logger,
            Guid publicId);

        [LoggerMessage(
            EventId = LogEvents.VideoContentTypeMismatch,
            Level = LogLevel.Warning,
            Message = "Video {PublicId} upload content type did not match the expected type.")]
        private static partial void LogVideoContentTypeMismatch(
            ILogger logger,
            Guid publicId);

        [LoggerMessage(
            EventId = LogEvents.VideoValidationRejected,
            Level = LogLevel.Warning,
            Message = "Rejected video request for video {PublicId} by user {UserId} with reason {Reason}.")]
        private static partial void LogVideoValidationRejected(
            ILogger logger,
            Guid? publicId,
            string? userId,
            string reason);

        [LoggerMessage(
            EventId = LogEvents.VideoOperationRejected,
            Level = LogLevel.Warning,
            Message = "Rejected video operation for video {PublicId} by user {UserId} with reason {Reason}.")]
        private static partial void LogVideoOperationRejected(
            ILogger logger,
            Guid? publicId,
            string? userId,
            string reason);

        [LoggerMessage(
            EventId = LogEvents.VideoUploadFilesMissing,
            Level = LogLevel.Warning,
            Message = "Uploaded files were not found for video {PublicId} owned by {UserId}.")]
        private static partial void LogVideoUploadFilesMissing(
            ILogger logger,
            Guid publicId,
            string userId);

        [LoggerMessage(
            EventId = LogEvents.VideoUploadSizeInvalid,
            Level = LogLevel.Warning,
            Message = "Uploaded {FileKind} size is invalid for video {PublicId} owned by {UserId}.")]
        private static partial void LogVideoUploadSizeInvalid(
            ILogger logger,
            string fileKind,
            Guid publicId,
            string userId);

        [LoggerMessage(
            EventId = LogEvents.VideoStorageCleanupFailed,
            Level = LogLevel.Warning,
            Message = "Failed to delete storage object {ObjectKey} for video {PublicId}.")]
        private static partial void LogVideoStorageCleanupFailed(
            ILogger logger,
            Exception exception,
            string objectKey,
            Guid publicId);
    }
}
