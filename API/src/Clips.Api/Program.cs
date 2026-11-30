using Amazon.S3;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Authentication;
using Clips.Application.Interfaces.Email;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Domain.seeder;
using Clips.Infrastructure.Options;
using Clips.Infrastructure.Persistence;
using Clips.Infrastructure.Services;
using Clips.Infrastructure.Services.Authentication;
using Clips.Infrastructure.Services.Email;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("Env/config.json");

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddOpenApi();

builder.Services.AddCors();


builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sql=>sql.MigrationsAssembly("Clips.Infrastructure"));
    
});
builder.Services.AddScoped<IVideoService, VideoService>();
builder.Services.AddScoped<IOtpService,OtpService>();
builder.Services.AddScoped<IPendingRegistrationService, PendingRegistrationService>();
builder.Services.AddScoped<IAuthService,AuthService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IRefreshTokenService,RefreshTokenService>();
//JWT
builder.Services.AddScoped<IJwtService, JwtService>();

builder.Services.AddOptions<jwtSettings>()
	.BindConfiguration(jwtSettings.SectionName)
	.ValidateDataAnnotations()
	.ValidateOnStart();
// S3

builder.Services.AddOptions<S3Options>()
        .BindConfiguration(S3Options.SectionName)
        .ValidateDataAnnotations()
        .ValidateOnStart();

builder.Services.AddSingleton<IAmazonS3>(sp =>
{
    var s3 = sp.GetRequiredService<IOptions<S3Options>>().Value;
    return new AmazonS3Client(s3.AccessKey, s3.SecretKey, new AmazonS3Config
    {
        ServiceURL = s3.ServiceUrl,
        ForcePathStyle = s3.ForcePathStyle,
        AuthenticationRegion = s3.Region ?? "us-east-1",
        UseHttp = s3.UseHttp
    });
});
builder.Services.AddScoped<IFileStorageService, S3StorageService>();

builder.Services.AddIdentityCore<User>(o =>
{
    o.Password.RequiredLength = 6;
    o.Password.RequireDigit = false;
    o.Password.RequireUppercase = false;
    o.Password.RequireLowercase = false;
    o.Password.RequireNonAlphanumeric = false;

    o.SignIn.RequireConfirmedEmail = true;
}).AddRoles<IdentityRole>()
.AddRoleManager<RoleManager<IdentityRole>>()
.AddSignInManager<SignInManager<User>>()
.AddUserManager<UserManager<User>>()
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

var _jwtSettings = builder.Configuration
    .GetSection(jwtSettings.SectionName)
    .Get<jwtSettings>()
    ?? throw new InvalidOperationException("JWT settings are missing.");

if (string.IsNullOrWhiteSpace(_jwtSettings.SecretKey))
    throw new InvalidOperationException("JWT SecretKey is required.");

if (Encoding.UTF8.GetByteCount(_jwtSettings.SecretKey) < 32)
    throw new InvalidOperationException("JWT SecretKey must be at least 32 bytes.");

if (string.IsNullOrWhiteSpace(_jwtSettings.Issuer) ||
    string.IsNullOrWhiteSpace(_jwtSettings.Audience))
{
    throw new InvalidOperationException("JWT Issuer and Audience are required.");
}

if (_jwtSettings.AccessTokenExpirationMinutes <= 0 ||
    _jwtSettings.RefreshTokenExpirationDays <= 0)
{
    throw new InvalidOperationException("JWT token expiration values must be positive.");
}

builder.Services.AddSingleton(_jwtSettings);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
.AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = _jwtSettings.Issuer,

            ValidateAudience = true,
            ValidAudience = _jwtSettings.Audience,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(_jwtSettings.SecretKey)),

            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),

            NameClaimType = System.Security.Claims.ClaimTypes.NameIdentifier,
            RoleClaimType = System.Security.Claims.ClaimTypes.Role
        };
    });

builder.Services
    .AddOptions<AuthSettings>()
    .BindConfiguration("AuthSettings")
    .ValidateOnStart();

builder.Services.AddSingleton(sp =>
    sp.GetRequiredService<IOptions<AuthSettings>>().Value);

// ---------------------------------------------------------------
// OTP / Pending Registration Settings
// ---------------------------------------------------------------
var pendingRegistrationSettings = builder.Configuration
    .GetSection(PendingRegistrationSettings.SectionName)
    .Get<PendingRegistrationSettings>()
    ?? throw new InvalidOperationException(
        "PendingRegistration settings are missing.");

if (string.IsNullOrWhiteSpace(pendingRegistrationSettings.OtpHashSecret))
{
    throw new InvalidOperationException(
        "OTP hash secret is required.");
}

try
{
    var secret = Convert.FromBase64String(
        pendingRegistrationSettings.OtpHashSecret);

    if (secret.Length < 32)
    {
        throw new InvalidOperationException(
            "OTP hash secret must contain at least 32 bytes.");
    }
}
catch (FormatException)
{
    throw new InvalidOperationException(
        "OTP hash secret must be valid Base64.");
}

if (pendingRegistrationSettings.RegistrationExpirationHours <= 0 ||
    pendingRegistrationSettings.OtpLength < 4 ||
    pendingRegistrationSettings.OtpLength > 8 ||
    pendingRegistrationSettings.OtpExpirationMinutes <= 0 ||
    pendingRegistrationSettings.OtpResendCooldownSeconds < 0 ||
    pendingRegistrationSettings.MaxOtpAttempts <= 0 ||
    pendingRegistrationSettings.MaxOtpResendCount < 0)
{
    throw new InvalidOperationException(
        "PendingRegistration settings are invalid.");
}

builder.Services.AddSingleton(pendingRegistrationSettings);

// ---------------------------------------------------------------
// Email Settings
// ---------------------------------------------------------------
builder.Services
    .AddOptions<EmailSettings>()
    .Bind(builder.Configuration.GetSection(EmailSettings.SectionName))
    .Validate(
        settings =>
            !string.IsNullOrWhiteSpace(settings.Host) &&
            settings.Port > 0 &&
            !string.IsNullOrWhiteSpace(settings.Username) &&
            !string.IsNullOrWhiteSpace(settings.Password) &&
            !string.IsNullOrWhiteSpace(settings.FromEmail),
        "Email settings are invalid.")
    .ValidateOnStart();


var app = builder.Build();
await RoleSeeder.SeedRolesAsync(app.Services);


// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();


var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
app.UseCors(a => a.AllowAnyHeader().AllowAnyMethod().WithOrigins(origins));

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
