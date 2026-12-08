using FileService.Core.Storage;
using FileService.Domain.MediaAssets;

namespace FileService.Core.MediaAssets.Get;

internal static class MediaFileResponseFactory
{
    public static MediaFileResponse Create(MediaAsset asset, PresignedUrl? downloadUrl) =>
        new(
            asset.Id.Value,
            asset.OriginalFileName.Value,
            asset.Status.ToString(),
            asset.Storage?.ContentType.Value ?? asset.ContentType.Value,
            asset.Storage?.Size.Value ?? asset.Size.Value,
            asset.Purpose.ToString(),
            asset.IsTemporary,
            asset.TargetEntityType,
            asset.TargetEntityId,
            asset.CreatedAt,
            downloadUrl?.Url,
            downloadUrl is null ? null : "GET",
            downloadUrl?.ExpiresAtUtc);
}
