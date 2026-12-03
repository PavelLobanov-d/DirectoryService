namespace FileService.Domain.MediaAssets;

public sealed record MediaAssetId(Guid Value)
{
    public static MediaAssetId New() => new(Guid.CreateVersion7());
}
