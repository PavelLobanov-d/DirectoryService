using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;

namespace FileService.UnitTests;

internal static class MediaAssetsTestData
{
    public static readonly DateTime Now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    public static EntityReference Target() =>
        EntityReference.Create(
            ExternalEntityType.Create("course").Value,
            Guid.CreateVersion7()).Value;

    public static MediaAsset CreateAsset(
        MediaPurpose purpose = MediaPurpose.UserAvatar,
        string fileName = "avatar.png",
        string contentType = "image/png",
        long size = 1024,
        bool temporary = false,
        EntityReference? target = null)
    {
        EntityReference? actualTarget = target ?? (temporary ? null : Target());

        return MediaAsset.Create(
            purpose,
            FileName.Create(fileName).Value,
            MimeType.Create(contentType).Value,
            MediaSize.Create(size).Value,
            UploaderId.Create(Guid.CreateVersion7()).Value,
            actualTarget,
            temporary,
            TimeSpan.FromHours(24),
            Now).Value;
    }

    public static MediaStorageObject CreateStorage(
        MediaAsset asset,
        string storageKey = "media/2026/avatar.png",
        string? checksum = null,
        string etag = "\"etag\"",
        string? contentType = null,
        long? size = null)
    {
        return MediaStorageObject.Create(
            asset.Id,
            StorageKey.Create(storageKey).Value,
            ContentChecksum.Create(checksum ?? new string('a', ContentChecksum.Length)).Value,
            StorageETag.Create(etag).Value,
            MimeType.Create(contentType ?? asset.ContentType.Value).Value,
            MediaSize.Create(size ?? asset.Size.Value).Value,
            Now).Value;
    }
}
