using Amazon.S3;
using Amazon.S3.Model;
using Clips.Application.Logging;
using Clips.Infrastructure.Options;
using Clips.Infrastructure.Services.Storage;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Clips.UnitTests.Infrastructure.Services;

public class S3StorageServiceTests
{
    private const string BucketName = "clips-test";
    private const string AccessKey = "AKIAEXAMPLEACCESSKEY";
    private const string SecretKey = "example-secret-key";
    private const string PresignedUrl =
        "https://signed.example/object?X-Amz-Signature=secret-signature";

    [Fact]
    public async Task CreatePresignedPostAsync_LogsObjectKeyWithoutPresignedFields()
    {
        var s3 = Substitute.For<IAmazonS3>();
        s3.CreatePresignedPostAsync(Arg.Any<CreatePresignedPostRequest>())
            .Returns(new CreatePresignedPostResponse
            {
                Url = "https://upload.example/bucket",
                Fields = new Dictionary<string, string>
                {
                    ["key"] = "videos/a.mp4",
                    ["policy"] = "base64-policy",
                    ["signature"] = "secret-signature"
                }
            });
        var harness = CreateHarness(s3);

        var result = await harness.Service.CreatePresignedPostAsync(
            "videos/a.mp4",
            "video/mp4",
            1,
            1024,
            TimeSpan.FromMinutes(5),
            TestContext.Current.CancellationToken);

        result.Url.Should().Be("https://upload.example/bucket");
        result.Fields.Should().ContainKey("signature");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.PresignedPostCreated);
        entry.Level.Should().Be(LogLevel.Information);
        entry.State["ObjectKey"].Should().Be("videos/a.mp4");
        entry.State["Bucket"].Should().Be(BucketName);

        harness.Logger.Entries.ShouldNotContainSecret("secret-signature");
        harness.Logger.Entries.ShouldNotContainSecret("base64-policy");
        harness.Logger.Entries.ShouldNotContainSecret("https://upload.example");
        harness.Logger.Entries.ShouldNotContainSecret(AccessKey);
        harness.Logger.Entries.ShouldNotContainSecret(SecretKey);
    }

    [Fact]
    public async Task GetPresignedUrlAsync_DoesNotLogUrlOrCredentials()
    {
        var s3 = Substitute.For<IAmazonS3>();
        s3.GetPreSignedURL(Arg.Any<GetPreSignedUrlRequest>())
            .Returns(PresignedUrl);
        var harness = CreateHarness(s3);

        var result = await harness.Service.GetPresignedUrlAsync(
            "videos/a.mp4",
            TestContext.Current.CancellationToken);

        result.Should().Be(PresignedUrl);
        harness.Logger.Entries.Should().BeEmpty();
        harness.Logger.Entries.ShouldNotContainSecret(PresignedUrl);
        harness.Logger.Entries.ShouldNotContainSecret(AccessKey);
        harness.Logger.Entries.ShouldNotContainSecret(SecretKey);
    }

    [Fact]
    public async Task UploadAsync_LogsStoredObjectWithoutStreamContents()
    {
        var s3 = Substitute.For<IAmazonS3>();
        s3.PutObjectAsync(
                Arg.Any<PutObjectRequest>(),
                Arg.Any<CancellationToken>())
            .Returns(new PutObjectResponse());
        var harness = CreateHarness(s3);
        const string fileContents = "avatar-bytes-secret";
        await using var stream = new MemoryStream(
            System.Text.Encoding.UTF8.GetBytes(fileContents));

        var objectKey = await harness.Service.UploadAsync(
            stream,
            "avatar.png",
            "image/png",
            "avatars",
            TestContext.Current.CancellationToken);

        objectKey.Should().StartWith("avatars/").And.EndWith(".png");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.ObjectStored);
        entry.Level.Should().Be(LogLevel.Information);
        entry.State["ObjectKey"].Should().Be(objectKey);
        entry.State["Bucket"].Should().Be(BucketName);

        harness.Logger.Entries.ShouldNotContainSecret(fileContents);
        harness.Logger.Entries.ShouldNotContainSecret(AccessKey);
        harness.Logger.Entries.ShouldNotContainSecret(SecretKey);
    }

    [Fact]
    public async Task DeleteAsync_StorageFailure_LogsWarningAndRethrows()
    {
        var s3 = Substitute.For<IAmazonS3>();
        var exception = new AmazonS3Exception("delete failed");
        s3.DeleteObjectAsync(
                Arg.Any<DeleteObjectRequest>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException<DeleteObjectResponse>(exception));
        var harness = CreateHarness(s3);

        Func<Task> act = () => harness.Service.DeleteAsync(
            "videos/a.mp4",
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<AmazonS3Exception>();

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.ObjectDeleteFailed);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.Exception.Should().BeSameAs(exception);
        entry.State["ObjectKey"].Should().Be("videos/a.mp4");
        entry.State["Bucket"].Should().Be(BucketName);
        entry.Message.Should().NotContain(AccessKey);
        entry.Message.Should().NotContain(SecretKey);
    }

    private static TestHarness CreateHarness(IAmazonS3 s3)
    {
        var options = Options.Create(new S3Options
        {
            ServiceUrl = "https://s3.example",
            AccessKey = AccessKey,
            SecretKey = SecretKey,
            BucketName = BucketName
        });
        var logger = new TestLogger<S3StorageService>();

        return new TestHarness(
            new S3StorageService(s3, options, logger),
            logger);
    }

    private sealed record TestHarness(
        S3StorageService Service,
        TestLogger<S3StorageService> Logger);
}
