using Clips.Application.DTOs.Storage;

namespace Clips.Application.Interfaces;

public interface IFileStorageService
{
    Task<string> UploadAsync(Stream content, string fileName,
                             string contentType,
                             string folder, CancellationToken ct = default);

    Task DeleteAsync(string objectKey, CancellationToken ct = default);

    Task<string> GetPresignedUrlAsync(string objectKey, CancellationToken ct = default);

    Task<StorageObjectMetadataDto?> GetObjectMetadataAsync(
        string objectKey,
        CancellationToken ct = default);

    Task<PresignedPostDto> CreatePresignedPostAsync(
        string objectKey,
        string contentType,
        long minBytes,
        long maxBytes,
        TimeSpan expiry,
        CancellationToken ct = default);
}
