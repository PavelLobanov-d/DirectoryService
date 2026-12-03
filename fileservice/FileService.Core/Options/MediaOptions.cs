namespace FileService.Core.Options;

public sealed class MediaOptions
{
    public const string SectionName = "FileService:Media";

    public int TemporaryLifetimeHours { get; set; } = 24;

    public TimeSpan TemporaryLifetime =>
        TimeSpan.FromHours(TemporaryLifetimeHours > 0 ? TemporaryLifetimeHours : 24);
}
