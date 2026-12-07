using Clips.Application.DTOs.Authentication;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Authentication;
using Clips.Application.Interfaces.Email;
using Clips.Application.Logging;
using Clips.Application.models;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Logging;
using Clips.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Clips.Infrastructure.Services.Authentication;
public partial class PasswordService : IPasswordService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<User> _userManager;
    private readonly IOtpService _otpService;
    private readonly IEmailService _emailService;
    private readonly IRefreshTokenService _refreshTokenService;
    private readonly PasswordSettings _passwrdSettings;
    private readonly ILogger<PasswordService> _logger;

    public PasswordService(ApplicationDbContext context,  UserManager<User> userManager,
                            IOtpService optService , IEmailService emailService,
                            IRefreshTokenService refreshTokenService,
                            IOptions<PasswordSettings> passwrdSettings,
                            ILogger<PasswordService> logger)
    {
        _context=context;
        _userManager=userManager;
        _otpService=optService;
        _emailService=emailService;
        _refreshTokenService=refreshTokenService;
        _passwrdSettings=passwrdSettings.Value;
        _logger=logger;
    }

    private static readonly ApiResponse GenericOk = ApiResponse.Ok(
        " a password reset code has been sent."); // => to pervent Email enumeration

    const string genericFail =
            "Invalid or expired reset code. Please request a new one.";

    public async Task<ApiResponse> RequestResetAsync(ForgotPasswordRequestDto request, CancellationToken cancellationToken = default)
    {
        if(string.IsNullOrWhiteSpace(request.Email))
        {
            LogResetRejected(
                _logger,
                userId: null,
                maskedEmail: null,
                reason: "MissingEmail");
            return ApiResponse.Fail("Email is Required");
        }
        
        var email= request.Email.Trim();
        var normalizeEmail= _userManager.NormalizeEmail(email);

        var user= await _userManager.FindByEmailAsync(email);
        if (user is null|| !user.EmailConfirmed)
            return GenericOk;
        
        var now = DateTime.UtcNow;

        var row= await _context.Set<PasswordReset>().FirstOrDefaultAsync(x=>x.UserId == user.Id, cancellationToken);

        if (row is not null &&
            row.UsedAtUtc is null &&
            row.ExpiresAtUtc > now &&
            row.LastCodeSentAtUtc is not null &&
            now < row.LastCodeSentAtUtc.Value.AddSeconds(_passwrdSettings.ResendCooldownSeconds))
        {
                LogResetCooldown(_logger, user.Id);
                return GenericOk;
        }
        
        var code= _otpService.GenerateOtp();
        if (row is null)
        {
            row= new PasswordReset
            {
                Id=Guid.NewGuid(),
                UserId=user.Id,
                CreatedAtUtc=now
            };
            await _context.Set<PasswordReset>().AddAsync(row,cancellationToken);

        }

        row.Email= email;
        row.NormalizedEmail= normalizeEmail ?? string.Empty;
        row.CodeHash= _otpService.HashOtp(code);
        row.ExpiresAtUtc= now.AddMinutes(_passwrdSettings.CodeExpirationMinutes);
        row.Attempts=0;
        row.UsedAtUtc=null;
        await _context.SaveChangesAsync(cancellationToken);

        try
        {
            await _emailService.SendEmailAsync(
                email,
                "Your CvAi password reset code",
                $"Your password reset code is: {code}\n" +
                $"This code expires in {_passwrdSettings.CodeExpirationMinutes} minutes.\n" +
                "If you did not request a password reset, you can ignore this email.",
                cancellationToken);
        }
        catch (Exception ex)
        {
            LogResetEmailFailed(_logger, ex, user.Id);

            // The response stays generic: no signal to the caller either way.
            return GenericOk;
        }

        row.LastCodeSentAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        LogResetRequested(_logger, user.Id);

        return GenericOk;

    }

    public async Task<ApiResponse> ResetPasswordAsync(ResetPasswordRequestDto request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Code) ||
            string.IsNullOrWhiteSpace(request.NewPassword) ||
            string.IsNullOrWhiteSpace(request.ConfirmPassword))
        {
            LogResetRejected(
                _logger,
                userId: null,
                maskedEmail: LogSanitizer.MaskEmail(request.Email),
                reason: "MissingFields");

            return ApiResponse.Fail(
                "Email, verification code, and the new password are required.");
        }

        if (!string.Equals(
                request.NewPassword,
                request.ConfirmPassword,
                StringComparison.Ordinal))
        {
            LogResetRejected(
                _logger,
                userId: null,
                maskedEmail: LogSanitizer.MaskEmail(request.Email),
                reason: "PasswordMismatch");

            return ApiResponse.Fail(
                "The new password and confirmation password do not match.");
        }

        var normalizedEmail = _userManager.NormalizeEmail(
            request.Email.Trim());

        var row = await _context.Set<PasswordReset>()
            .FirstOrDefaultAsync(
                x => x.NormalizedEmail == normalizedEmail,
                cancellationToken);

         var now = DateTime.UtcNow;
         if (row is null)
        {
            LogResetRejected(
                _logger,
                userId: null,
                maskedEmail: LogSanitizer.MaskEmail(request.Email),
                reason: "UnknownEmail");

            return ApiResponse.Fail(genericFail);
        }

        if (row.UsedAtUtc is not null || row.ExpiresAtUtc <= now)
        {
            LogResetRejected(
                _logger,
                row.UserId,
                maskedEmail: null,
                reason: "ExpiredOrUsed");

            return ApiResponse.Fail(genericFail);
        }

        if (row.Attempts >= _passwrdSettings.MaxAttempts)
        {
            LogResetRejected(
                _logger,
                row.UserId,
                maskedEmail: null,
                reason: "MaxAttempts");

            return ApiResponse.Fail(
                "Maximum reset attempts reached. Please request a new code.");
        }

        if (!_otpService.VerifyOtp(request.Code.Trim(), row.CodeHash))
        {
            row.Attempts++;

            if (row.Attempts >= _passwrdSettings.MaxAttempts)
            {
                row.ExpiresAtUtc = now;
            }

            await _context.SaveChangesAsync(cancellationToken);

            LogResetRejected(
                _logger,
                row.UserId,
                maskedEmail: null,
                reason: "InvalidCode");

            return ApiResponse.Fail(genericFail);
        }

        var user = await _userManager.FindByIdAsync(row.UserId);

        if (user is null)
        {
            _context.Set<PasswordReset>().Remove(row);
            await _context.SaveChangesAsync(cancellationToken);

            LogResetRejected(
                _logger,
                row.UserId,
                maskedEmail: null,
                reason: "UserMissing");

            return ApiResponse.Fail(genericFail);
        }

        foreach (var passwordValidator in _userManager.PasswordValidators)
        {
            var validationResult = await passwordValidator.ValidateAsync(
                _userManager,
                user,
                request.NewPassword);

            if (!validationResult.Succeeded)
            {
                var errors = string.Join(
                    " ",
                    validationResult.Errors.Select(x => x.Description));

                LogResetRejected(
                    _logger,
                    row.UserId,
                    maskedEmail: null,
                    reason: "ValidationFailed");

                return ApiResponse.Fail(errors);
            }
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);

        var resetResult = await _userManager.ResetPasswordAsync(
            user,
            resetToken,
            request.NewPassword);

        if (!resetResult.Succeeded)
        {
            LogResetRejected(
                _logger,
                row.UserId,
                maskedEmail: null,
                reason: "ResetFailed");

            return ApiResponse.Fail(
                string.Join(
                    " ",
                    resetResult.Errors.Select(x => x.Description)));
        }

        row.UsedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _refreshTokenService.RevokeAllAsync(user.Id, cancellationToken);

        LogResetSucceeded(_logger, user.Id);

        return ApiResponse.Ok(
            "Password has been reset successfully. Please log in again.");

    }

    [LoggerMessage(
        EventId = LogEvents.PasswordResetRequested,
        Level = LogLevel.Information,
        Message = "Sent a password reset code for user {UserId}.")]
    private static partial void LogResetRequested(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.PasswordResetCooldown,
        Level = LogLevel.Information,
        Message = "Skipped a password reset request for user {UserId} during the resend cooldown.")]
    private static partial void LogResetCooldown(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.PasswordResetEmailFailed,
        Level = LogLevel.Error,
        Message = "Failed to send a password reset email for user {UserId}.")]
    private static partial void LogResetEmailFailed(
        ILogger logger,
        Exception exception,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.PasswordResetSucceeded,
        Level = LogLevel.Information,
        Message = "Password reset succeeded for user {UserId}.")]
    private static partial void LogResetSucceeded(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.PasswordResetRejected,
        Level = LogLevel.Warning,
        Message = "Rejected a password reset for user {UserId} ({MaskedEmail}) with reason {Reason}.")]
    private static partial void LogResetRejected(
        ILogger logger,
        string? userId,
        string? maskedEmail,
        string reason);
}
