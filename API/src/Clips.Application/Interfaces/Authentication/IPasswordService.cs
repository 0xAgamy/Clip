using System;
using Clips.Application.DTOs.Authentication;
using Clips.Application.models;

namespace Clips.Application.Interfaces.Authentication;

public interface IPasswordService
{
        Task<ApiResponse> RequestResetAsync(
        ForgotPasswordRequestDto request,
        CancellationToken cancellationToken = default);


            Task<ApiResponse> ResetPasswordAsync(
        ResetPasswordRequestDto request,
        CancellationToken cancellationToken = default);

}
