using Amazon.S3;
using Amazon.S3.Model;
using Clips.Application.DTOs.Storage;
using Clips.Application.Interfaces;
using Clips.Application.Logging;
using Clips.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net;

namespace Clips.Infrastructure.Services.Storage;

public partial class S3StorageService : IFileStorageService
{
    private readonly IAmazonS3 _s3;
    private readonly S3Options _options;
    private readonly ILogger<S3StorageService> _logger;

    public S3StorageService(
        IAmazonS3 s3,
        IOptions<S3Options> options,
        ILogger<S3StorageService> logger)
    {
        _s3 = s3;
        _options = options.Value;
        _logger = logger;
    }

    public async Task DeleteAsync(string objectKey, CancellationToken ct = default)
    {
        try
        {
            await _s3.DeleteObjectAsync(
                new DeleteObjectRequest
                {
                    BucketName = _options.BucketName,
                    Key = objectKey
                },
                ct);
        }
        catch (Exception ex)
        {
            LogObjectDeleteFailed(
                _logger,
                ex,
                objectKey,
                _options.BucketName);

            throw;
        }
    }

    public Task<string> GetPresignedUrlAsync(string objectKey, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var url = _s3.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName,
            Key = objectKey,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.AddMinutes(_options.PresignExpiryMinutes),
            Protocol = _options.UseHttp ? Protocol.HTTP : Protocol.HTTPS
        });

        return Task.FromResult(url);
    }

    public async Task<StorageObjectMetadataDto?> GetObjectMetadataAsync(
        string objectKey,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);

        try
        {
            var response = await _s3.GetObjectMetadataAsync(
                new GetObjectMetadataRequest
                {
                    BucketName = _options.BucketName,
                    Key = objectKey
                },
                ct);

            return new StorageObjectMetadataDto
            {
                SizeBytes = response.ContentLength,
                ContentType = response.ContentType,
                LastModifiedUtc = response.LastModified?.ToUniversalTime()
            };
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<PresignedPostDto> CreatePresignedPostAsync(
        string objectKey,
        string contentType,
        long minBytes,
        long maxBytes,
        TimeSpan expiry,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(objectKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        if (minBytes < 0)
            throw new ArgumentOutOfRangeException(nameof(minBytes), "Minimum size cannot be negative.");

        if (maxBytes < minBytes)
            throw new ArgumentOutOfRangeException(
                nameof(maxBytes),
                "Maximum size must be greater than or equal to the minimum size.");

        if (expiry <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(expiry), "Expiry must be positive.");

        ct.ThrowIfCancellationRequested();

        var expiresAtUtc = DateTime.UtcNow.Add(expiry);

        var request = new CreatePresignedPostRequest
        {
            BucketName = _options.BucketName,
            Key = objectKey,
            Expires = expiresAtUtc,
            Fields = new Dictionary<string, string>
            {
                ["Content-Type"] = contentType
            },
            Conditions =
            [
                S3PostCondition.ContentLengthRange(minBytes, maxBytes)
            ]
        };

        // The SDK adds exact-match conditions for the bucket, key and form fields.
        var response = await _s3.CreatePresignedPostAsync(request);

        LogPresignedPostCreated(
            _logger,
            objectKey,
            _options.BucketName);

        return new PresignedPostDto
        {
            Url = response.Url,
            Fields = response.Fields,
            ExpiresAtUtc = expiresAtUtc
        };
    }

    public async Task<string> UploadAsync(
        Stream content,
        string fileName,
        string contentType,
        string folder,
        CancellationToken ct = default)
    {
        var extension = Path.GetExtension(fileName);
        var objectKey = $"{folder}/{Guid.NewGuid():N}{extension.ToLowerInvariant()}";

        var request = new PutObjectRequest
        {
            BucketName = _options.BucketName,
            Key = objectKey,
            InputStream = content,
            ContentType = string.IsNullOrWhiteSpace(contentType)
                ? "application/octet-stream"
                : contentType,
            AutoCloseStream = false
        };

        await _s3.PutObjectAsync(request, ct);

        LogObjectStored(
            _logger,
            objectKey,
            _options.BucketName);

        return objectKey;
    }

    [LoggerMessage(
        EventId = LogEvents.PresignedPostCreated,
        Level = LogLevel.Information,
        Message = "Created presigned POST for object {ObjectKey} in bucket {Bucket}.")]
    private static partial void LogPresignedPostCreated(
        ILogger logger,
        string objectKey,
        string bucket);

    [LoggerMessage(
        EventId = LogEvents.ObjectStored,
        Level = LogLevel.Information,
        Message = "Stored object {ObjectKey} in bucket {Bucket}.")]
    private static partial void LogObjectStored(
        ILogger logger,
        string objectKey,
        string bucket);

    [LoggerMessage(
        EventId = LogEvents.ObjectDeleteFailed,
        Level = LogLevel.Warning,
        Message = "Failed to delete object {ObjectKey} in bucket {Bucket}.")]
    private static partial void LogObjectDeleteFailed(
        ILogger logger,
        Exception exception,
        string objectKey,
        string bucket);
}
