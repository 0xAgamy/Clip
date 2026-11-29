
using Clips.Application.DTOs.Account;
using Clips.Application.DTOs.Authentication;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Authentication;
using Clips.Application.models;
using Clips.Domain.Models;
using Microsoft.AspNetCore.Identity;

namespace Clips.Infrastructure.Services.Authentication;

public class AuthService : IAuthService
{
    private readonly UserManager<User> _userManager;
    private readonly IJwtService _jwtService;
    private readonly IPendingRegistrationService _pendingRegistrationService;

    public AuthService(UserManager<User> userManager, IJwtService jwtService, IPendingRegistrationService pendingRegistration)
    {
        _userManager=userManager;
        _jwtService=jwtService;
        _pendingRegistrationService=pendingRegistration;
        
    }
    public Task<ApiResponseGeneric<LoginResponseDto>> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    public Task<ApiResponseGeneric<RegisterResponseDto>> RegisterAsync(RegisterRequestDto request, CancellationToken cancellationToken = default)
    {
       return  _pendingRegistrationService.RegisterAsync(request,cancellationToken);
        
    }
}
