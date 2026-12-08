using CSharpFunctionalExtensions;
using FileService.Core.Storage;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.MediaAssets;

public sealed class MediaStorageObjectFactory
{
    private readonly IObjectStorage _objectStorage;

    public MediaStorageObjectFactory(IObjectStorage objectStorage)
    {
        _objectStorage = objectStorage;
    }

    public Task<Result<StoredObjectMetadata, Error>> ReadMetadataAsync(
        MediaStorageLocation location,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(location);

        return _objectStorage.GetObjectMetadataAsync(location.Bucket, location.Key, cancellationToken);
    }

    public async Task<Result<MediaStorageObject, Error>> CreateAsync(
        MediaAsset asset,
        MediaStorageLocation location,
        StoredObjectMetadata metadata,
        DateTime utcNow,
        CancellationToken cancellationToken,
        bool forceFullChecksum = false)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(location);
        ArgumentNullException.ThrowIfNull(metadata);

        Result<ContentChecksum, Error> checksumResult = forceFullChecksum
            ? await ComputeChecksumAsync(location, cancellationToken).ConfigureAwait(false)
            : await ResolveChecksumAsync(metadata, location, cancellationToken).ConfigureAwait(false);

        if (checksumResult.IsFailure)
            return checksumResult.Error;

        Result<StorageETag, Error> etagResult = StorageETag.Create(metadata.ETag);
        if (etagResult.IsFailure)
            return etagResult.Error;

        Result<MediaSize, Error> sizeResult = MediaSize.Create(metadata.SizeBytes);
        if (sizeResult.IsFailure)
            return sizeResult.Error;

        return MediaStorageObject.Create(
            asset.Id,
            location.Key,
            checksumResult.Value,
            etagResult.Value,
            metadata.ContentType,
            sizeResult.Value,
            utcNow);
    }

    private async Task<Result<ContentChecksum, Error>> ResolveChecksumAsync(
        StoredObjectMetadata metadata,
        MediaStorageLocation location,
        CancellationToken cancellationToken)
    {
        Result<ContentChecksum, Error>? checksum = TryParseChecksum(metadata.ChecksumSha256);
        if (checksum is not null)
            return checksum.Value;

        return await ComputeChecksumAsync(location, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ContentChecksum, Error>> ComputeChecksumAsync(
        MediaStorageLocation location,
        CancellationToken cancellationToken)
    {
        Result<string, Error> hashResult = await _objectStorage
            .ComputeContentSha256Async(location.Bucket, location.Key, cancellationToken)
            .ConfigureAwait(false);

        if (hashResult.IsFailure)
            return hashResult.Error;

        return ContentChecksum.Create(hashResult.Value);
    }

    private static Result<ContentChecksum, Error>? TryParseChecksum(string? checksumSha256)
    {
        if (string.IsNullOrWhiteSpace(checksumSha256))
            return null;

        byte[] raw;

        try
        {
            raw = Convert.FromBase64String(checksumSha256);
        }
        catch (FormatException)
        {
            return null;
        }

        if (raw.Length != 32)
            return null;

        return ContentChecksum.Create(Convert.ToHexString(raw));
    }
}
