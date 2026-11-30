using Clips.Application.DTOs.Account;
using Clips.Application.DTOs.Authentication;
using Clips.Application.Interfaces;
using Clips.Domain.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Clips.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;
        public AuthController(IAuthService authService)
        {
            _authService=authService;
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
    }
}
