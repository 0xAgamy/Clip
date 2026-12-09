using Clips.Application.DTOs.Authentication;
using Clips.Application.Interfaces;
using Clips.Application.Logging;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace Clips.Infrastructure.Services
{
    public partial class JwtService : IJwtService
    {

        private readonly jwtSettings _jwtSettings;
        private readonly UserManager<User> _userManager;
        private readonly ILogger<JwtService> _logger;

        public JwtService(
        IOptions<jwtSettings> settings,
        UserManager<User> userManager,
        ILogger<JwtService> logger)
        {
            _jwtSettings = settings.Value;
            _userManager = userManager;
            _logger = logger;
        }

        public async Task<AccessTokenResultDto> GenerateAccessTokenAsync(string userId, string? deviceId, CancellationToken cancellationToken = default)
        {
            var user = await _userManager.FindByIdAsync(userId);

            if (user is null)
            {
                LogUserNotFound(_logger, userId);
                throw new InvalidOperationException("User does not exist.");
            }

            var roles = await _userManager.GetRolesAsync(user);

            var now = DateTime.UtcNow;

            var expiresAtUtc = now.AddMinutes(
                _jwtSettings.AccessTokenExpirationMinutes);

            var claims = new List<Claim>
            {
                new(JwtRegisteredClaimNames.Sub, user.Id),
                new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
                new(ClaimTypes.NameIdentifier, user.Id),
                new(ClaimTypes.Name, user.DisplayName),
                new(ClaimTypes.Email, user.Email ?? string.Empty)
                
            };
            if (!string.IsNullOrWhiteSpace(deviceId))
                    claims.Add(new Claim("device_id", deviceId));

            claims.AddRange(roles.Select(role =>
                new Claim(ClaimTypes.Role, role)));

            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(_jwtSettings.SecretKey));

            var credentials = new SigningCredentials(
                key,
                SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: _jwtSettings.Issuer,
                audience: _jwtSettings.Audience,
                claims: claims,
                notBefore: now,
                expires: expiresAtUtc,
                signingCredentials: credentials);

            var result = new AccessTokenResultDto
            {
                Token = new JwtSecurityTokenHandler().WriteToken(token),
                ExpiresAtUtc = expiresAtUtc
            };

            LogTokenGenerated(_logger, user.Id);

            return result;
        }

        [LoggerMessage(
            EventId = LogEvents.JwtTokenGenerated,
            Level = LogLevel.Information,
            Message = "Generated an access token for user {UserId}.")]
        private static partial void LogTokenGenerated(
            ILogger logger,
            string userId);

        [LoggerMessage(
            EventId = LogEvents.JwtUserNotFound,
            Level = LogLevel.Warning,
            Message = "Cannot generate an access token because user {UserId} was not found.")]
        private static partial void LogUserNotFound(
            ILogger logger,
            string userId);
    }
}
