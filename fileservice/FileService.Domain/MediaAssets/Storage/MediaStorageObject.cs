using CSharpFunctionalExtensions;
using FileService.Domain.MediaAssets.ValueObjects;
using Shared.Kernel.ErrorsShared;

namespace FileService.Domain.MediaAssets.Storage;

public sealed class MediaStorageObject
{
    private MediaStorageObject()
    {
    }

    private MediaStorageObject(
        MediaStorageObjectId id,
        MediaAssetId mediaAssetId,
        StorageKey storageKey,
        ContentChecksum checksum,
        StorageETag etag,
        MimeType contentType,
        MediaSize size,
        DateTime createdAt)
    {
        Id = id;
        MediaAssetId = mediaAssetId;
        StorageKey = storageKey;
        Checksum = checksum;
        ETag = etag;
        ContentType = contentType;
        Size = size;
        CreatedAt = createdAt;
    }

    public MediaStorageObjectId Id { get; private set; } = null!;

    public MediaAssetId MediaAssetId { get; private set; } = null!;

    public StorageKey StorageKey { get; private set; } = null!;

    public ContentChecksum Checksum { get; private set; } = null!;

    public StorageETag ETag { get; private set; } = null!;

    public MimeType ContentType { get; private set; } = null!;

    public MediaSize Size { get; private set; } = null!;

    public DateTime CreatedAt { get; private set; }

    public static Result<MediaStorageObject, Error> Create(
        MediaAssetId mediaAssetId,
        StorageKey storageKey,
        ContentChecksum checksum,
        StorageETag etag,
        MimeType contentType,
        MediaSize size,
        DateTime createdAt)
    {
        if (mediaAssetId.Value == Guid.Empty)
        {
            return Error.Validation(
                "media.storage_object.asset_id_required",
                "Объект хранилища должен ссылаться на медиафайл.",
                "mediaAssetId");
        }

        return new MediaStorageObject(
            MediaStorageObjectId.New(),
            mediaAssetId,
            storageKey,
            checksum,
            etag,
            contentType,
            size,
            createdAt);
    }
}
