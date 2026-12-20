using System.Security.Claims;
using System.Text;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace Clips.Api.Extensions;

public static class AuthenticationExtensions
{
    public static IServiceCollection AddAuthenticationServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddJwtAuthentication(configuration);
        services.AddIdentityServices();

        return services;
    }

    private static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var settings = configuration
            .GetSection(jwtSettings.SectionName)
            .Get<jwtSettings>()
            ?? throw new InvalidOperationException("JWT settings are missing.");

        ValidateJwtSettings(settings);

        services.AddOptions<jwtSettings>()
            .BindConfiguration(jwtSettings.SectionName)
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Issuer),
                "JWT:Issuer is required.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Audience),
                "JWT:Audience is required.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.SecretKey),
                "JWT:SecretKey is required.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.SecretKey) &&
                           Encoding.UTF8.GetByteCount(options.SecretKey) >= 32,
                "JWT:SecretKey must be at least 32 bytes.")
            .Validate(
                options => options.AccessTokenExpirationMinutes > 0,
                "JWT:AccessTokenExpirationMinutes must be positive.")
            .Validate(
                options => options.RefreshTokenExpirationDays > 0,
                "JWT:RefreshTokenExpirationDays must be positive.")
            .ValidateOnStart();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = settings.Issuer,

                    ValidateAudience = true,
                    ValidAudience = settings.Audience,

                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(settings.SecretKey)),

                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),

                    NameClaimType = ClaimTypes.NameIdentifier,
                    RoleClaimType = ClaimTypes.Role
                };

                // Browsers cannot set Authorization headers on hub
                // connections, so SignalR passes the token as ?access_token=.
                // Accept it only for hub paths, never for regular API routes.
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;

                        if (!string.IsNullOrEmpty(accessToken) &&
                            path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    }
                };
            });

        return services;
    }

    private static IServiceCollection AddIdentityServices(this IServiceCollection services)
    {
        services.AddIdentityCore<User>(options =>
        {
            options.Password.RequiredLength = 6;
            options.Password.RequireDigit = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireNonAlphanumeric = false;

            options.SignIn.RequireConfirmedEmail = true;
        })
        .AddRoles<IdentityRole>()
        .AddRoleManager<RoleManager<IdentityRole>>()
        .AddSignInManager<SignInManager<User>>()
        .AddUserManager<UserManager<User>>()
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .AddDefaultTokenProviders();

        return services;
    }

    private static void ValidateJwtSettings(jwtSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.SecretKey))
            throw new InvalidOperationException("JWT SecretKey is required.");

        if (Encoding.UTF8.GetByteCount(settings.SecretKey) < 32)
            throw new InvalidOperationException("JWT SecretKey must be at least 32 bytes.");

        if (string.IsNullOrWhiteSpace(settings.Issuer) ||
            string.IsNullOrWhiteSpace(settings.Audience))
        {
            throw new InvalidOperationException("JWT Issuer and Audience are required.");
        }

        if (settings.AccessTokenExpirationMinutes <= 0 ||
            settings.RefreshTokenExpirationDays <= 0)
        {
            throw new InvalidOperationException("JWT token expiration values must be positive.");
        }
    }
}
