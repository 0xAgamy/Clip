using Clips.Application.DTOs.Account;
using Clips.Application.DTOs.Authentication;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Authentication;
using Clips.Application.models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Clips.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;
        private readonly IPasswordService _passwordService;
        public AuthController(IAuthService authService,IPasswordService passwordService)
        {
            _authService=authService;
            _passwordService=passwordService;
        }


        [HttpPost("Login")]
        public async Task<IActionResult> Login([FromBody] LoginRequestDto request, CancellationToken cancellationToken)
        {
            var result= await _authService.LoginAsync(request,cancellationToken);
            return result.Success
                ? Ok(result)
                : BadRequest(result);
        }




        [HttpPost("Register")]
        public async Task<IActionResult> Register([FromBody]RegisterRequestDto request, CancellationToken cancellationToken)
        {
           var result = await _authService.RegisterAsync(request,cancellationToken);
           
            return result.Success
                ? Ok(result)
                : BadRequest(result);
                
        }


        [HttpPost("resend-otp")]
        public async Task<IActionResult>ResndOtp([FromBody] ResendEmailOtpRequestDto request, CancellationToken cancellationToken)
        {
            var result= await _authService.ResendOtpAsync(request, cancellationToken);
            return result.Success
                ? Ok(result)
                : BadRequest(result); 
        }

        [HttpPost("verify-email")]
        public async Task<IActionResult>VerfiyEmail([FromBody] VerifyEmailOtpRequestDto request, CancellationToken cancellationToken)
        {
            var result= await _authService.VerifyEmailAsync(request,cancellationToken);
            return result.Success
                ? Ok(result)
                : BadRequest(result); 
        }


        [HttpPost("refresh-token")]
        [AllowAnonymous]
        public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequestDto request,CancellationToken cancellationToken)
        {
            var result=  await _authService.RefreshAccessTokenAsync(request,cancellationToken);
            return result.Success
                ? Ok(result)
                : BadRequest(result); 
        }


        [HttpPost("logout")]
        [AllowAnonymous]
        public async Task<IActionResult> Logout([FromBody] LogoutRequestDto request, CancellationToken cancellationToken)
        {
            var result= await _authService.LogoutAsync(request,cancellationToken);
            return result.Success
                ? Ok(result)
                : BadRequest(result);
        }
        [HttpPost("logout-all")]
        [Authorize]
        public async Task<IActionResult> LogoutAll(CancellationToken cancellationToken)
        {
            var userId= User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized(ApiResponse.Fail(
                    "Authenticated user ID is required."));
            }
            var result = await _authService.RevokeAllSessionsAsync(
            userId,
            cancellationToken);

            return result.Success
                ? Ok(result)
                : Unauthorized(result);
        }

        [HttpDelete("account")]
        [Authorize]
        public async Task<IActionResult>DeleteAccount([FromBody] DeleteAccountRequestDto request, CancellationToken cancellationToken)
        {
            var userId= User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized(ApiResponse.Fail(
                    "Authenticated user ID is required."));
            }

            var result = await _authService.DeleteAccountAsync(
            userId,
            request,
            cancellationToken);

            return result.Success
                ? Ok(result)
                : Unauthorized(result);
        }

         [HttpPost("forgot-password")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequestDto request,CancellationToken cancellationToken)
        {
            var result = await _passwordService.RequestResetAsync(
                request,
                cancellationToken);

            return result.Success
                ? Ok(result)
                : BadRequest(result);
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> PasswordReset([FromBody] ResetPasswordRequestDto request, CancellationToken cancellationToken)
        {
            var result= await _passwordService.ResetPasswordAsync(request,cancellationToken);

            return result.Success
            ? Ok(result)
            : BadRequest(result);
        }

    }
}
