namespace Clips.Application.DTOs.Storage;

public sealed class StorageObjectMetadataDto
{
    public long SizeBytes { get; init; }

    public string? ContentType { get; init; }

    public DateTime? LastModifiedUtc { get; init; }
}
