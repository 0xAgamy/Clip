namespace Clips.Application.DTOs.Account
{
    public class LoginRequestDto
    {

        public string Password { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
    }
}
