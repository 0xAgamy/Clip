using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Users;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Storage;
using Clips.Application.Logging;
using Clips.Application.models;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Clips.Infrastructure.Services;

public partial class FollowService : IFollowService
{
    private readonly ApplicationDbContext _context;
    private readonly IAvatarService _avatarService;
    private readonly ILogger<FollowService> _logger;
    private readonly VideoSettings _settings;

    public FollowService(
        ApplicationDbContext context,
        IAvatarService avatarService,
        ILogger<FollowService> logger,
        IOptions<VideoSettings> videoSettings)
    {
        _context = context;
        _avatarService = avatarService;
        _logger = logger;
        _settings = videoSettings.Value;
    }

    public async Task<ApiResponseGeneric<FollowResultDto>> FollowAsync(
        string userId,
        string targetUserId,
        CancellationToken cancellationToken = default)
    {
        if (userId == targetUserId)
        {
            LogFollowRejected(_logger, userId, targetUserId, "SelfFollow");

            return Fail<FollowResultDto>(
                "You cannot follow yourself.",
                ApiErrorType.Validation);
        }

        var target = await ResolveTargetAsync(targetUserId, cancellationToken);

        if (target is null)
        {
            return Fail<FollowResultDto>("User not found.", ApiErrorType.NotFound);
        }

        var alreadyFollowing = await IsFollowingAsync(userId, targetUserId, cancellationToken);

        if (!alreadyFollowing)
        {
            _context.Set<Follow>().Add(new Follow
            {
                FollowerId = userId,
                FollowingId = targetUserId
            });

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                LogUserFollowed(_logger, userId, targetUserId);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                // Concurrent follow inserted the same row first; following is idempotent.
                _context.ChangeTracker.Clear();
            }
            catch (DbUpdateException ex) when (IsForeignKeyViolation(ex))
            {
                _context.ChangeTracker.Clear();

                return Fail<FollowResultDto>("User not found.", ApiErrorType.NotFound);
            }
        }

        var (followerCount, followingCount) =
            await GetTargetCountsAsync(targetUserId, cancellationToken);

        return ApiResponseGeneric<FollowResultDto>.Ok(
            new FollowResultDto
            {
                Following = true,
                FollowerCount = followerCount,
                FollowingCount = followingCount
            },
            "User followed.");
    }

    public async Task<ApiResponseGeneric<FollowResultDto>> UnfollowAsync(
        string userId,
        string targetUserId,
        CancellationToken cancellationToken = default)
    {
        var target = await ResolveTargetAsync(targetUserId, cancellationToken);

        if (target is null)
        {
            return Fail<FollowResultDto>("User not found.", ApiErrorType.NotFound);
        }

        var follow = await _context.Set<Follow>()
            .FirstOrDefaultAsync(
                item => item.FollowerId == userId && item.FollowingId == targetUserId,
                cancellationToken);

        if (follow is not null)
        {
            _context.Set<Follow>().Remove(follow);
            await _context.SaveChangesAsync(cancellationToken);
            LogUserUnfollowed(_logger, userId, targetUserId);
        }

        var (followerCount, followingCount) =
            await GetTargetCountsAsync(targetUserId, cancellationToken);

        return ApiResponseGeneric<FollowResultDto>.Ok(
            new FollowResultDto
            {
                Following = false,
                FollowerCount = followerCount,
                FollowingCount = followingCount
            },
            "User unfollowed.");
    }

    public async Task<ApiResponseGeneric<FollowStatusDto>> GetStatusAsync(
        string? currentUserId,
        string targetUserId,
        CancellationToken cancellationToken = default)
    {
        var target = await ResolveTargetAsync(targetUserId, cancellationToken);

        if (target is null)
        {
            return Fail<FollowStatusDto>("User not found.", ApiErrorType.NotFound);
        }

        var (followerCount, followingCount) =
            await GetTargetCountsAsync(targetUserId, cancellationToken);

        return ApiResponseGeneric<FollowStatusDto>.Ok(
            new FollowStatusDto
            {
                Following = !string.IsNullOrWhiteSpace(currentUserId) &&
                            await IsFollowingAsync(currentUserId, targetUserId, cancellationToken),
                FollowerCount = followerCount,
                FollowingCount = followingCount
            },
            "Follow status retrieved.");
    }

    public async Task<ApiResponseGeneric<PagedResult<FollowUserDto>>> GetFollowersAsync(
        string? currentUserId,
        string targetUserId,
        FollowQuery query,
        CancellationToken cancellationToken = default)
    {
        var target = await ResolveTargetAsync(targetUserId, cancellationToken);

        if (target is null)
        {
            return Fail<PagedResult<FollowUserDto>>(
                "User not found.",
                ApiErrorType.NotFound);
        }

        var (page, pageSize) = NormalizePaging(query);

        var follows = _context.Set<Follow>()
            .AsNoTracking()
            .Where(follow => follow.FollowingId == targetUserId);

        var totalCount = await follows.CountAsync(cancellationToken);

        var pageItems = await follows
            .Include(follow => follow.Follower)
            .OrderByDescending(follow => follow.CreatedAt)
            .ThenBy(follow => follow.FollowerId)
            .Skip((int)Math.Min((long)(page - 1) * pageSize, int.MaxValue))
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return await BuildPageAsync(currentUserId, pageItems, follow => follow.Follower, page, pageSize, totalCount, cancellationToken);
    }

    public async Task<ApiResponseGeneric<PagedResult<FollowUserDto>>> GetFollowingAsync(
        string? currentUserId,
        string targetUserId,
        FollowQuery query,
        CancellationToken cancellationToken = default)
    {
        var target = await ResolveTargetAsync(targetUserId, cancellationToken);

        if (target is null)
        {
            return Fail<PagedResult<FollowUserDto>>(
                "User not found.",
                ApiErrorType.NotFound);
        }

        var (page, pageSize) = NormalizePaging(query);

        var follows = _context.Set<Follow>()
            .AsNoTracking()
            .Where(follow => follow.FollowerId == targetUserId);

        var totalCount = await follows.CountAsync(cancellationToken);

        var pageItems = await follows
            .Include(follow => follow.Following)
            .OrderByDescending(follow => follow.CreatedAt)
            .ThenBy(follow => follow.FollowingId)
            .Skip((int)Math.Min((long)(page - 1) * pageSize, int.MaxValue))
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return await BuildPageAsync(currentUserId, pageItems, follow => follow.Following, page, pageSize, totalCount, cancellationToken);
    }

    private async Task<ApiResponseGeneric<PagedResult<FollowUserDto>>> BuildPageAsync(
        string? currentUserId,
        List<Follow> pageItems,
        Func<Follow, User> userSelector,
        int page,
        int pageSize,
        int totalCount,
        CancellationToken cancellationToken)
    {
        var followedIds = await GetFollowedIdsAsync(
            currentUserId,
            pageItems.Select(item => userSelector(item).Id).ToList(),
            cancellationToken);

        var items = new List<FollowUserDto>(pageItems.Count);

        foreach (var item in pageItems)
        {
            items.Add(await MapFollowUserAsync(item, userSelector(item), followedIds, cancellationToken));
        }

        return ApiResponseGeneric<PagedResult<FollowUserDto>>.Ok(
            new PagedResult<FollowUserDto>
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            },
            "Users retrieved.");
    }

    private async Task<FollowUserDto> MapFollowUserAsync(
        Follow follow,
        User user,
        HashSet<string> followedIds,
        CancellationToken cancellationToken)
    {
        var profileImageUrl = string.IsNullOrWhiteSpace(user.AvatarKey)
            ? null
            : await _avatarService.GetAvatarUrlAsync(user.AvatarKey, cancellationToken);

        return new FollowUserDto
        {
            UserId = user.Id,
            DisplayName = user.DisplayName,
            Bio = user.Bio,
            ProfileImageUrl = profileImageUrl,
            FollowedAt = follow.CreatedAt,
            FollowedByMe = followedIds.Contains(user.Id)
        };
    }

    private async Task<HashSet<string>> GetFollowedIdsAsync(
        string? currentUserId,
        List<string> candidateIds,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUserId) || candidateIds.Count == 0)
        {
            return [];
        }

        var followedIds = await _context.Set<Follow>()
            .AsNoTracking()
            .Where(follow =>
                follow.FollowerId == currentUserId &&
                candidateIds.Contains(follow.FollowingId))
            .Select(follow => follow.FollowingId)
            .ToListAsync(cancellationToken);

        return followedIds.ToHashSet(StringComparer.Ordinal);
    }

    private async Task<User?> ResolveTargetAsync(
        string targetUserId,
        CancellationToken cancellationToken)
    {
        return await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(user => user.Id == targetUserId, cancellationToken);
    }

    private async Task<bool> IsFollowingAsync(
        string userId,
        string targetUserId,
        CancellationToken cancellationToken)
    {
        return await _context.Set<Follow>()
            .AsNoTracking()
            .AnyAsync(
                follow => follow.FollowerId == userId && follow.FollowingId == targetUserId,
                cancellationToken);
    }

    private async Task<(int FollowerCount, int FollowingCount)> GetTargetCountsAsync(
        string targetUserId,
        CancellationToken cancellationToken)
    {
        var followerCount = await _context.Set<Follow>()
            .AsNoTracking()
            .CountAsync(follow => follow.FollowingId == targetUserId, cancellationToken);

        var followingCount = await _context.Set<Follow>()
            .AsNoTracking()
            .CountAsync(follow => follow.FollowerId == targetUserId, cancellationToken);

        return (followerCount, followingCount);
    }

    private (int Page, int PageSize) NormalizePaging(FollowQuery query)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize <= 0
            ? _settings.DefaultFollowPageSize
            : Math.Min(query.PageSize, _settings.MaxFollowPageSize);

        return (page, pageSize);
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        };
    }

    private static bool IsForeignKeyViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.ForeignKeyViolation
        };
    }

    private static ApiResponseGeneric<T> Fail<T>(
        string message,
        ApiErrorType errorType)
    {
        return ApiResponseGeneric<T>.Fail(message, errorType);
    }

    [LoggerMessage(
        EventId = LogEvents.UserFollowed,
        Level = LogLevel.Information,
        Message = "User {FollowerUserId} followed user {TargetUserId}.")]
    private static partial void LogUserFollowed(
        ILogger logger,
        string followerUserId,
        string targetUserId);

    [LoggerMessage(
        EventId = LogEvents.UserUnfollowed,
        Level = LogLevel.Information,
        Message = "User {FollowerUserId} unfollowed user {TargetUserId}.")]
    private static partial void LogUserUnfollowed(
        ILogger logger,
        string followerUserId,
        string targetUserId);

    [LoggerMessage(
        EventId = LogEvents.FollowRejected,
        Level = LogLevel.Warning,
        Message = "Rejected follow action by user {FollowerUserId} on user {TargetUserId} with reason {Reason}.")]
    private static partial void LogFollowRejected(
        ILogger logger,
        string followerUserId,
        string targetUserId,
        string reason);
}
