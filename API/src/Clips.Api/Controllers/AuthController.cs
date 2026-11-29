using Clips.Application.DTOs.Account;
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


        // [HttpPost("Login")]
        // public async Task<ActionResult<UserDto>>Login(LoginDto modal)
        // {
        //     var user = await _userManager.FindByEmailAsync(modal.Email);
        //     if (user== null) return Unauthorized("Invalid Email Or Password");
        //     if (user.EmailConfirmed == false) return Unauthorized("Please,Check Your Email");

        //     var result = await _signInManager.CheckPasswordSignInAsync(user, modal.Password,false);

        //     if (!result.Succeeded)
        //         return Unauthorized("invalid email or password");
            
        //     return  CreateUser(user);

        // }

        [HttpPost("Register")]
        public async Task<IActionResult> Register([FromBody]RegisterRequestDto request, CancellationToken cancellationToken)
        {
           var result = await _authService.RegisterAsync(request,cancellationToken);
           
            return result.Success
                ? Ok(result)
                : BadRequest(result);
                
        }
        // [Authorize]
        // [HttpGet("Refresh-User-Token")]
        // public async Task<ActionResult<UserDto>> RefreshUserToken()
        // {
        //     var user = await _userManager.FindByEmailAsync(User.FindFirstValue(ClaimTypes.Email) ?? string.Empty);
        //      if (user == null) return Unauthorized("User no longer exists");
        //     return CreateUser(user);
        // }
        // private  UserDto CreateUser(User user)
        // {
        //     return new UserDto
        //     {
        //         id= user.Id,
        //         Name= user.UserName ?? string.Empty,
        //         JWT = _jwtService.CreateJwt(user),
        //         Email= user.Email ?? string.Empty,
        //     };

            
        // }
        // private async Task<bool> CheckEmailExixt(string email)
        // {
        //     return await _userManager.Users.AnyAsync(e=>e.Email== email);
        // }
    }
}
