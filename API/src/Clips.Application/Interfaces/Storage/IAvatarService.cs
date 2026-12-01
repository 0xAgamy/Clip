namespace Clips.Application.Interfaces.Storage;

public interface IAvatarService
{
    Task<string> UploadAvatarAsync(
        string userId,
        Stream fileStream,
        string fileName,
        string contentType,
        long fileSize,
        CancellationToken cancellationToken = default);

    Task DeleteAvatarAsync(
        string userId,
        CancellationToken cancellationToken = default);

    Task DeleteAvatarByKeyAsync(
        string avatarKey,
        CancellationToken cancellationToken = default);

    Task<string> GetAvatarUrlAsync(
        string? avatarKey,
        CancellationToken cancellationToken = default);
}
