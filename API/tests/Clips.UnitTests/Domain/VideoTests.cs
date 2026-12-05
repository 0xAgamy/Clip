using Clips.Domain.Enums;
using Clips.Domain.Models;
using FluentAssertions;

namespace Clips.UnitTests.Domain;

public class VideoTests
{
    [Fact]
    public void NewVideo_HasPendingUploadStatusAndPublicVisibility()
    {
        var video = new Video();

        video.Status.Should().Be(VideoStatus.PendingUpload);
        video.Visibility.Should().Be(VideoVisibility.Public);
    }

    [Fact]
    public void NewVideo_HasPublicId()
    {
        var video = new Video();

        video.PublicId.Should().NotBe(Guid.Empty);
    }
}
