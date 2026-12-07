using System;
using System.Security.Cryptography;
using System.Text;
using Clips.Application.DTOs.Authentication;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Authentication;
using Clips.Application.Logging;
using Clips.Application.Settings;
using Clips.Domain.Enums;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Clips.Infrastructure.Services.Authentication;

public partial class RefreshTokenService : IRefreshTokenService
{
    private readonly ApplicationDbContext _context;
    private readonly  jwtSettings _jwtSettings;
    private readonly  AuthSettings _authSettings;
    private readonly ILogger<RefreshTokenService> _logger;

    public RefreshTokenService(
        ApplicationDbContext context,
        IOptions<jwtSettings> jwtSettings,
        AuthSettings authSettings,
        ILogger<RefreshTokenService> logger)
    {
        _context=context;
        _jwtSettings=jwtSettings.Value;
        _authSettings=authSettings;
        _logger=logger;
    }

    public async Task<RefreshTokenResultDto> CreateAsync(CreateRefreshTokenDto request, CancellationToken cancellationToken = default)
    {
       if (string.IsNullOrWhiteSpace(request.UserId))
            throw new ArgumentException("User ID is required.");

        if (string.IsNullOrWhiteSpace(request.DeviceId))
            throw new ArgumentException("Device ID is required.");

        var deviceId = request.DeviceId.Trim();
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                cancellationToken);
        
        var now= DateTime.UtcNow;
        var otherActiveDevicesCount = await _context.Set<RefreshToken>()
            .Where(x =>
                x.UserId == request.UserId &&
                x.DeviceId != deviceId &&
                x.RevokedAtUtc == null &&
                x.ExpiresAtUtc > now)
            .Select(x => x.DeviceId)
            .Distinct()
            .CountAsync(cancellationToken);

        if (otherActiveDevicesCount >= _authSettings.MaxActiveDevices)
        {
            LogDeviceLimitReached(
                _logger,
                request.UserId,
                _authSettings.MaxActiveDevices);

            throw new InvalidOperationException(
                "Maximum active devices limit reached.");
        }
        var previousSessions = await _context.Set<RefreshToken>()
            .Where(x =>
                x.UserId == request.UserId &&
                x.DeviceId == deviceId &&
                x.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var session in previousSessions)
        {
            session.RevokedAtUtc = now;
        }
        
         var rawToken = GenerateToken();

        var expiresAtUtc = now.AddDays(
            _jwtSettings.RefreshTokenExpirationDays);

        var entity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            DeviceId = deviceId,
            DeviceName = request.DeviceName?.Trim(),
            DeviceType = request.DeviceType?.Trim(),
            TokenHash = HashToken(rawToken),
            CreatedAtUtc = now,
            LastUsedAtUtc = now,
            ExpiresAtUtc = expiresAtUtc
        };

        await _context.Set<RefreshToken>().AddAsync(entity, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        LogTokenCreated(_logger, entity.UserId);

        return new RefreshTokenResultDto
        {
            Token = rawToken,
            ExpiresAtUtc = expiresAtUtc
        };

    }

    public async Task RevokeAllAsync(string userId, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        await _context.Set<RefreshToken>()
        
            .Where(x =>
                x.UserId == userId &&
                x.RevokedAtUtc == null &&
                x.ExpiresAtUtc > now)
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(x => x.RevokedAtUtc, now),
                cancellationToken);

        LogTokensRevoked(_logger, userId);
    }

    public async Task<bool> RevokeAsync(string userId, string deviceId, CancellationToken cancellationToken = default)
    {
        var tokens = await _context.Set<RefreshToken>()
            .Where(x =>
                x.UserId == userId &&
                x.DeviceId == deviceId &&
                x.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        if (tokens.Count == 0)
        {
            LogTokenRejected(_logger, userId, "NotFound");
            return false;
        }

        var now = DateTime.UtcNow;

        foreach (var token in tokens)
        {
            token.RevokedAtUtc = now;
        }

        await _context.SaveChangesAsync(cancellationToken);

        LogTokenRevoked(_logger, userId);

        return true;
    }

    public async Task<bool> RevokeByTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            LogTokenRejected(_logger, userId: null, reason: "Empty");
            return false;
        }

        var tokenHash = HashToken(token);
        var now = DateTime.UtcNow;

        var revokedRows = await _context.Set<RefreshToken>()
            .Where(x =>
                x.TokenHash == tokenHash &&
                x.RevokedAtUtc == null)
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(x => x.RevokedAtUtc, now),
                cancellationToken);

        if (revokedRows > 0)
        {
            LogTokenRevokedByToken(_logger);
        }
        else
        {
            LogTokenRejected(_logger, userId: null, reason: "NotFound");
        }

        return revokedRows > 0;
        

    }

    public async Task<RefreshTokenRotationResultDto> RotateAsync(string token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            LogTokenRejected(_logger, userId: null, reason: "Empty");

            return new RefreshTokenRotationResultDto
            {
                Status = RefreshTokenRotationStatus.Invalid
            };
        }

        var tokenHash = HashToken(token);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var entity = await _context.Set<RefreshToken>()
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.TokenHash == tokenHash,
                    cancellationToken);

            if (entity is null)
            {
                LogTokenRejected(_logger, userId: null, reason: "NotFound");

                return new RefreshTokenRotationResultDto
                {
                    Status = RefreshTokenRotationStatus.Invalid
                };
            }

            var now = DateTime.UtcNow;

            if (entity.RevokedAtUtc is not null)
            {
                var graceEndsAt = entity.RevokedAtUtc.Value.AddSeconds(
                    _authSettings.RefreshTokenReuseGraceSeconds);

                if (entity.ReplacedByTokenHash is not null)
                {
                    if (now > graceEndsAt)
                    {
                        LogTokenReuseDetected(_logger, entity.UserId);

                        await RevokeAllAsync(entity.UserId, cancellationToken);

                        return new RefreshTokenRotationResultDto
                        {
                            Status = RefreshTokenRotationStatus.Reused,
                            UserId = entity.UserId,
                            DeviceId = entity.DeviceId
                        };
                    }
                    var graceRotated = await RotateCoreAsync(
                        entity,
                        tokenHash,
                        now,
                        withinGrace: true,
                        cancellationToken);

                    if (graceRotated is not null)
                        return graceRotated;

                    continue;
                }

                LogTokenRejected(
                    _logger,
                    entity.UserId,
                    reason: "Revoked");

                return new RefreshTokenRotationResultDto
                {
                    Status = RefreshTokenRotationStatus.Invalid,
                    UserId = entity.UserId,
                    DeviceId = entity.DeviceId
                };
            }

            // Expired tokens cannot be redeemed.
            if (entity.ExpiresAtUtc <= now)
            {
                LogTokenRejected(
                    _logger,
                    entity.UserId,
                    reason: "Expired");

                return new RefreshTokenRotationResultDto
                {
                    Status = RefreshTokenRotationStatus.Invalid,
                    UserId = entity.UserId,
                    DeviceId = entity.DeviceId
                };
            }

            var rotated = await RotateCoreAsync(
                entity,
                tokenHash,
                now,
                withinGrace: false,
                cancellationToken);

            if (rotated is not null)
                return rotated;


        }

        LogTokenRejected(_logger, userId: null, reason: "Contention");

        return new RefreshTokenRotationResultDto
        {
            Status = RefreshTokenRotationStatus.Invalid
        };
    }


     private async Task<RefreshTokenRotationResultDto?> RotateCoreAsync(
        RefreshToken entity,
        string tokenHash,
        DateTime now,
        bool withinGrace,
        CancellationToken cancellationToken){
        var rawToken = GenerateToken();
        var newHash = HashToken(rawToken);
        var expiresAtUtc = now.AddDays(
            _jwtSettings.RefreshTokenExpirationDays);

        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);
        var claimedRows = withinGrace
            ? await _context.Set<RefreshToken>()
                .Where(x =>
                    x.TokenHash == tokenHash &&
                    x.ReplacedByTokenHash != null)
                .ExecuteUpdateAsync(
                    update => update
                        .SetProperty(x => x.ReplacedByTokenHash, newHash)
                        .SetProperty(x => x.LastUsedAtUtc, now),
                    cancellationToken)
            : await _context.Set<RefreshToken>()
                .Where(x =>
                    x.TokenHash == tokenHash &&
                    x.RevokedAtUtc == null)
                .ExecuteUpdateAsync(
                    update => update
                        .SetProperty(x => x.RevokedAtUtc, now)
                        .SetProperty(x => x.ReplacedByTokenHash, newHash)
                        .SetProperty(x => x.LastUsedAtUtc, now),
                    cancellationToken);

        if (claimedRows == 0)
            return null;

        await _context.Set<RefreshToken>().AddAsync(
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = entity.UserId,
                DeviceId = entity.DeviceId,
                DeviceName = entity.DeviceName,
                DeviceType = entity.DeviceType,
                TokenHash = newHash,
                CreatedAtUtc = now,
                LastUsedAtUtc = now,
                ExpiresAtUtc = expiresAtUtc
            },
            cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        LogTokenRotated(_logger, entity.UserId, withinGrace);

        return new RefreshTokenRotationResultDto
        {
            Status = RefreshTokenRotationStatus.Rotated,
            NewToken = new RefreshTokenResultDto
            {
                Token = rawToken,
                ExpiresAtUtc = expiresAtUtc
            },
            UserId = entity.UserId,
            DeviceId = entity.DeviceId
        };
    }

    private static string GenerateToken()
    {
        return Convert.ToBase64String(
                RandomNumberGenerator.GetBytes(64))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string HashToken(string token)
    {
        return Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    [LoggerMessage(
        EventId = LogEvents.RefreshTokenCreated,
        Level = LogLevel.Information,
        Message = "Created a refresh-token session for user {UserId}.")]
    private static partial void LogTokenCreated(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.RefreshTokenDeviceLimitReached,
        Level = LogLevel.Warning,
        Message = "User {UserId} reached the maximum of {MaxActiveDevices} active devices.")]
    private static partial void LogDeviceLimitReached(
        ILogger logger,
        string userId,
        int maxActiveDevices);

    [LoggerMessage(
        EventId = LogEvents.RefreshTokenRevoked,
        Level = LogLevel.Information,
        Message = "Revoked refresh-token sessions for user {UserId} on one device.")]
    private static partial void LogTokenRevoked(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.RefreshTokensRevoked,
        Level = LogLevel.Information,
        Message = "Revoked all active refresh-token sessions for user {UserId}.")]
    private static partial void LogTokensRevoked(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.RefreshTokenRevokedByToken,
        Level = LogLevel.Information,
        Message = "Revoked a refresh-token session by token.")]
    private static partial void LogTokenRevokedByToken(
        ILogger logger);

    [LoggerMessage(
        EventId = LogEvents.RefreshTokenRotated,
        Level = LogLevel.Information,
        Message = "Rotated a refresh token for user {UserId} (within grace: {WithinGrace}).")]
    private static partial void LogTokenRotated(
        ILogger logger,
        string userId,
        bool withinGrace);

    [LoggerMessage(
        EventId = LogEvents.RefreshTokenReuseDetected,
        Level = LogLevel.Warning,
        Message = "Detected reuse of a rotated refresh token for user {UserId} outside the grace window.")]
    private static partial void LogTokenReuseDetected(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.RefreshTokenRejected,
        Level = LogLevel.Debug,
        Message = "Rejected a refresh token for user {UserId} with reason {Reason}.")]
    private static partial void LogTokenRejected(
        ILogger logger,
        string? userId,
        string reason);
}
