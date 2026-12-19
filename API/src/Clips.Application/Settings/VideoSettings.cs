namespace Clips.Application.Settings;

public class VideoSettings
{
    public const string SectionName = "Video";

    public long MaxVideoBytes { get; set; } = 500L * 1024 * 1024;

    public long MaxThumbnailBytes { get; set; } = 5L * 1024 * 1024;

    public Dictionary<string, string> VideoContentTypesByExtension { get; set; } =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".mp4"] = "video/mp4",
            [".webm"] = "video/webm",
            [".mov"] = "video/quicktime"
        };

    public Dictionary<string, string> ThumbnailContentTypesByExtension { get; set; } =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".png"] = "image/png"
        };

    public int UploadTicketExpiryMinutes { get; set; } = 15;

    public int PendingUploadExpiryHours { get; set; } = 24;

    public int MaxPendingUploadsPerUser { get; set; } = 3;

    public int DefaultPageSize { get; set; } = 20;

    public int MaxPageSize { get; set; } = 50;

    public int RelatedVideosLimit { get; set; } = 10;

    public int CleanupIntervalSeconds { get; set; } = 30;

    public int CleanupBatchSize { get; set; } = 20;

    public int MaxCommentLength { get; set; } = 1000;

    public int DefaultCommentPageSize { get; set; } = 20;

    public int MaxCommentPageSize { get; set; } = 50;

    public int DefaultFollowPageSize { get; set; } = 20;

    public int MaxFollowPageSize { get; set; } = 50;

    public int DefaultNotificationPageSize { get; set; } = 20;

    public int MaxNotificationPageSize { get; set; } = 50;
}
