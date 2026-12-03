using Clips.Application.DTOs.Account;
using Clips.Application.DTOs.Authentication;
using Clips.Application.models;

namespace Clips.Application.Interfaces;

public interface IAuthService
{
    Task<ApiResponseGeneric<RegisterResponseDto>> RegisterAsync(
    RegisterRequestDto request,
    CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<LoginResponseDto>> LoginAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken = default);




    Task<ApiResponseGeneric<RegisterResponseDto>> SendOtpAsync(
    SendOtpRequestDto request,
    CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<RegisterResponseDto>> ResendOtpAsync(
        ResendEmailOtpRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ApiResponse> VerifyEmailAsync(
        VerifyEmailOtpRequestDto request,
        CancellationToken cancellationToken = default);


    Task<ApiResponseGeneric<RefreshAccessTokenResponseDto>> RefreshAccessTokenAsync(
    RefreshTokenRequestDto request,
    CancellationToken cancellationToken = default);


    Task<ApiResponse> RevokeAllSessionsAsync(
    string userId,
    CancellationToken cancellationToken = default);


    Task<ApiResponse> DeleteAccountAsync(
        string userId,
        DeleteAccountRequestDto request,
        CancellationToken cancellationToken = default);


    Task<ApiResponse> LogoutAsync(
        LogoutRequestDto request,
        CancellationToken cancellationToken = default);

}
