namespace Clips.Application.DTOs.Users;

public sealed class FollowStatusDto
{
    public bool Following { get; init; }

    public int FollowerCount { get; init; }

    public int FollowingCount { get; init; }
}
