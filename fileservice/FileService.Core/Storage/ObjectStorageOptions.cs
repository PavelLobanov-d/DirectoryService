namespace FileService.Core.Storage;

public sealed class ObjectStorageOptions
{
    public const string SectionName = "Storage";

    public const int MaxUrlLifetimeDays = 7;

    public string PicturesBucket { get; set; } = "pictures";

    public string VideosBucket { get; set; } = "videos";

    public string DocumentsBucket { get; set; } = "documents";

    public int UploadUrlLifetimeMinutes { get; set; } = 15;

    public int DownloadUrlLifetimeMinutes { get; set; } = 15;

    public int MultipartPartUrlLifetimeMinutes { get; set; } = 60;

    public TimeSpan UploadUrlLifetime => GetUrlLifetime(UploadUrlLifetimeMinutes);

    public TimeSpan DownloadUrlLifetime => GetUrlLifetime(DownloadUrlLifetimeMinutes);

    public TimeSpan MultipartPartUrlLifetime => GetUrlLifetime(MultipartPartUrlLifetimeMinutes);

    private static TimeSpan GetUrlLifetime(int minutes)
    {
        int boundedMinutes = Math.Clamp(minutes, 1, MaxUrlLifetimeDays * 24 * 60);

        return TimeSpan.FromMinutes(boundedMinutes);
    }
}
