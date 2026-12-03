namespace Clips.Application.DTOs.Authentication;
public class RefreshTokenResultDto
{
  public string Token { get; init; } = string.Empty;

    public DateTime ExpiresAtUtc { get; init; }
}
