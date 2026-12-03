using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Storage;
using Clips.Application.DTOs.Video;
using Clips.Application.Interfaces;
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
    public class VideoService : IVideoService
    {
        private readonly ApplicationDbContext _context;
        private readonly IFileStorageService _storage;
        private readonly ILogger<VideoService> _logger;
        private readonly VideoSettings _settings;

        public VideoService(
            ApplicationDbContext context,
            IFileStorageService storage,
            ILogger<VideoService> logger,
            IOptions<VideoSettings> videoSettings)
        {
            _context = context;
            _storage = storage;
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
                return Fail<VideoDetailsDto>(
                    "Video not found.",
                    ApiErrorType.NotFound);
            }

            return ApiResponseGeneric<VideoDetailsDto>.Ok(
                await BuildDetailsAsync(video, cancellationToken),
                "Video retrieved.");
        }

        public async Task<ApiResponseGeneric<PagedResult<VideoListItemDto>>> GetUserVideosAsync(
            string userId,
            VideoQuery query,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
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
                return Fail<VideoUploadTicketDto>(
                    "Authenticated user is required.",
                    ApiErrorType.Unauthorized);
            }

            if (!TryNormalizeTitle(model.Title, out var title, out var titleError))
            {
                return Fail<VideoUploadTicketDto>(
                    titleError!,
                    ApiErrorType.Validation);
            }

            if (!TryNormalizeDescription(
                    model.Description,
                    out var description,
                    out var descriptionError))
            {
                return Fail<VideoUploadTicketDto>(
                    descriptionError!,
                    ApiErrorType.Validation);
            }

            if (!TryResolveContentType(
                    model.FileName,
                    _settings.VideoContentTypesByExtension,
                    out var videoContentType))
            {
                return Fail<VideoUploadTicketDto>(
                    "Unsupported video file type.",
                    ApiErrorType.Validation);
            }

            if (!string.Equals(
                    model.ContentType?.Trim(),
                    videoContentType,
                    StringComparison.OrdinalIgnoreCase))
            {
                return Fail<VideoUploadTicketDto>(
                    "Video content type does not match the file extension.",
                    ApiErrorType.Validation);
            }

            if (!TryResolveContentType(
                    model.ThumbnailFileName,
                    _settings.ThumbnailContentTypesByExtension,
                    out var thumbnailContentType))
            {
                return Fail<VideoUploadTicketDto>(
                    "Unsupported thumbnail file type.",
                    ApiErrorType.Validation);
            }

            if (!string.Equals(
                    model.ThumbnailContentType?.Trim(),
                    thumbnailContentType,
                    StringComparison.OrdinalIgnoreCase))
            {
                return Fail<VideoUploadTicketDto>(
                    "Thumbnail content type does not match the file extension.",
                    ApiErrorType.Validation);
            }

            if (model.SizeBytes <= 0 || model.SizeBytes > _settings.MaxVideoBytes)
            {
                return Fail<VideoUploadTicketDto>(
                    $"Video size must be between 1 and {_settings.MaxVideoBytes} bytes.",
                    ApiErrorType.Validation);
            }

            if (model.ThumbnailSizeBytes <= 0 ||
                model.ThumbnailSizeBytes > _settings.MaxThumbnailBytes)
            {
                return Fail<VideoUploadTicketDto>(
                    $"Thumbnail size must be between 1 and {_settings.MaxThumbnailBytes} bytes.",
                    ApiErrorType.Validation);
            }

            if (!Enum.IsDefined(model.Visibility))
            {
                return Fail<VideoUploadTicketDto>(
                    "Invalid video visibility.",
                    ApiErrorType.Validation);
            }

            if (model.GameId is int gameId &&
                !await _context.Set<Game>().AnyAsync(
                    game => game.Id == gameId,
                    cancellationToken))
            {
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
                _logger.LogError(
                    ex,
                    "Failed to create upload tickets for user {UserId}",
                    userId);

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

            _logger.LogInformation(
                "Created pending video {PublicId} for user {UserId}",
                publicId,
                userId);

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
                return Fail<VideoDetailsDto>(
                    "Video not found.",
                    ApiErrorType.NotFound);
            }

            if (video.Status == VideoStatus.Ready)
            {
                return ApiResponseGeneric<VideoDetailsDto>.Ok(
                    await BuildDetailsAsync(video, cancellationToken),
                    "Video upload was already completed.");
            }

            if (video.Status != VideoStatus.PendingUpload)
            {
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
                _logger.LogError(
                    "Video {PublicId} has storage keys without a configured content type.",
                    publicId);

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
                return Fail<VideoDetailsDto>(
                    "Uploaded files were not found. Please upload them and try again.",
                    ApiErrorType.Conflict);
            }

            if (!ContentTypeMatches(videoMetadata.ContentType, expectedVideoContentType) ||
                !ContentTypeMatches(thumbnailMetadata.ContentType, expectedThumbnailContentType))
            {
                _logger.LogWarning(
                    "Video {PublicId} upload content type did not match the expected type.",
                    publicId);

                return Fail<VideoDetailsDto>(
                    "Uploaded file type does not match the requested type.",
                    ApiErrorType.Conflict);
            }

            if (videoMetadata.SizeBytes <= 0 ||
                videoMetadata.SizeBytes > _settings.MaxVideoBytes)
            {
                return Fail<VideoDetailsDto>(
                    "Uploaded video size is invalid.",
                    ApiErrorType.Conflict);
            }

            if (thumbnailMetadata.SizeBytes <= 0 ||
                thumbnailMetadata.SizeBytes > _settings.MaxThumbnailBytes)
            {
                return Fail<VideoDetailsDto>(
                    "Uploaded thumbnail size is invalid.",
                    ApiErrorType.Conflict);
            }

            video.SizeBytes = videoMetadata.SizeBytes;
            video.Status = VideoStatus.Ready;
            video.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Completed upload for video {PublicId} owned by {UserId}",
                publicId,
                userId);

            return ApiResponseGeneric<VideoDetailsDto>.Ok(
                await BuildDetailsAsync(video, cancellationToken),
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
                return Fail<VideoDetailsDto>(
                    "Video not found.",
                    ApiErrorType.NotFound);
            }

            if (!TryNormalizeTitle(model.Title, out var title, out var titleError))
            {
                return Fail<VideoDetailsDto>(
                    titleError!,
                    ApiErrorType.Validation);
            }

            if (!TryNormalizeDescription(
                    model.Description,
                    out var description,
                    out var descriptionError))
            {
                return Fail<VideoDetailsDto>(
                    descriptionError!,
                    ApiErrorType.Validation);
            }

            if (!Enum.IsDefined(model.Visibility))
            {
                return Fail<VideoDetailsDto>(
                    "Invalid video visibility.",
                    ApiErrorType.Validation);
            }

            if (model.GameId is int gameId &&
                !await _context.Set<Game>().AnyAsync(
                    game => game.Id == gameId,
                    cancellationToken))
            {
                return Fail<VideoDetailsDto>(
                    "Game not found.",
                    ApiErrorType.NotFound);
            }

            video.Title = title;
            video.Description = description;
            video.Visibility = model.Visibility;
            video.GameId = model.GameId;
            video.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Updated video {PublicId} owned by {UserId}",
                publicId,
                userId);

            return ApiResponseGeneric<VideoDetailsDto>.Ok(
                await BuildDetailsAsync(video, cancellationToken),
                "Video updated.");
        }

        public async Task<ApiResponse> DeleteAsync(
            string userId,
            Guid publicId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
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
                return ApiResponse.Fail(
                    "Video not found.",
                    ApiErrorType.NotFound);
            }

            var now = DateTime.UtcNow;
            video.DeletedAt = now;
            video.UpdatedAt = now;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Soft-deleted video {PublicId} owned by {UserId}",
                publicId,
                userId);

            return ApiResponse.Ok("Video deleted.");
        }

        private IQueryable<Video> BuildVideosQuery(VideoQuery query, bool includePrivate)
        {
            var videos = _context.Set<Video>()
                .AsNoTracking()
                .Where(video =>
                    video.DeletedAt == null &&
                    video.Status == VideoStatus.Ready &&
                    (includePrivate || video.Visibility == VideoVisibility.Public));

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
            CancellationToken cancellationToken)
        {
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
                CommentCount = video.CommentCount,
                CreatedAt = video.CreatedAt,
                UpdatedAt = video.UpdatedAt,
                Owner = new VideoOwnerDto
                {
                    UserId = video.UserId,
                    DisplayName = video.User.DisplayName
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
                    OwnerDisplayName = video.User.DisplayName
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
    }
}
