namespace Clips.Application.DTOs.Users;

public sealed class FollowResultDto
{
    public bool Following { get; init; }

    public int FollowerCount { get; init; }

    public int FollowingCount { get; init; }
}
