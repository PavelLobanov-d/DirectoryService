using CSharpFunctionalExtensions;
using FileService.Core.Storage;
using FileService.Domain;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;
using Shared.Core.Abstractions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.MediaAssets.Upload;

public sealed class CompleteUploadHandler : ICommandHandler<CompleteUploadResponse, CompleteUploadCommand>
{
    private const string ObjectNotFoundCode = "storage.object.not_found";
    private const string BucketNotFoundCode = "storage.bucket.not_found";

    private readonly IMediaAssetsRepository _repository;
    private readonly IMediaStorageLocationFactory _locationFactory;
    private readonly IObjectStorage _objectStorage;

    public CompleteUploadHandler(
        IMediaAssetsRepository repository,
        IMediaStorageLocationFactory locationFactory,
        IObjectStorage objectStorage)
    {
        _repository = repository;
        _locationFactory = locationFactory;
        _objectStorage = objectStorage;
    }

    public async Task<Result<CompleteUploadResponse, Errors>> ExecuteAsync(
        CompleteUploadCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.FileId == Guid.Empty)
            return FileErrors.InvalidAssetId().ToErrors();

        Result<MediaAsset?, Error> assetResult = await _repository
            .GetByIdAsync(new MediaAssetId(command.FileId), cancellationToken)
            .ConfigureAwait(false);

        if (assetResult.IsFailure)
            return assetResult.Error.ToErrors();

        MediaAsset? asset = assetResult.Value;

        Error? statusError = ValidateCompletionStatus(asset, command.FileId);
        if (statusError is not null)
            return statusError.ToErrors();

        Result<MediaStorageLocation, Error> locationResult = _locationFactory.Create(asset!);
        if (locationResult.IsFailure)
            return locationResult.Error.ToErrors();

        MediaStorageLocation location = locationResult.Value;

        Result<StoredObjectMetadata, Error> metadataResult = await _objectStorage
            .GetObjectMetadataAsync(location.Bucket, location.Key, cancellationToken)
            .ConfigureAwait(false);

        if (metadataResult.IsFailure)
        {
            if (metadataResult.Error.Code is ObjectNotFoundCode or BucketNotFoundCode)
                return FileErrors.UploadNotFound(command.FileId).ToErrors();

            return metadataResult.Error.ToErrors();
        }

        DateTime utcNow = DateTime.UtcNow;

        Result<MediaStorageObject, Error> storageResult = await CreateStorageObjectAsync(
                asset!,
                location,
                metadataResult.Value,
                utcNow,
                cancellationToken)
            .ConfigureAwait(false);

        if (storageResult.IsFailure)
            return storageResult.Error.ToErrors();

        UnitResult<Error> readyResult = MarkReady(asset!, storageResult.Value, utcNow);

        if (readyResult.IsFailure)
            return readyResult.Error.ToErrors();

        UnitResult<Error> saveResult = await _repository
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

        if (saveResult.IsFailure)
            return saveResult.Error.ToErrors();

        MediaStorageObject storage = storageResult.Value;

        return new CompleteUploadResponse(
            asset!.Id.Value,
            asset.Status.ToString(),
            storage.Size.Value,
            storage.ContentType.Value,
            storage.StorageKey.Value,
            storage.ETag.Value,
            storage.Checksum.Value,
            utcNow);
    }

    private static Error? ValidateCompletionStatus(MediaAsset? asset, Guid fileId)
    {
        if (asset is null || asset.Status == MediaStatus.Deleted)
            return FileErrors.AssetNotFound(fileId);

        if (asset.Status == MediaStatus.Ready)
            return FileErrors.CompletionAlreadyDone(fileId);

        if (asset.Status is not (MediaStatus.PendingUpload or MediaStatus.Uploading))
            return FileErrors.CompletionStatusConflict(asset.Status);

        return null;
    }

    private async Task<Result<MediaStorageObject, Error>> CreateStorageObjectAsync(
        MediaAsset asset,
        MediaStorageLocation location,
        StoredObjectMetadata metadata,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        Result<ContentChecksum, Error> checksumResult = await ResolveChecksumAsync(
                metadata,
                location,
                cancellationToken)
            .ConfigureAwait(false);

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

    private static UnitResult<Error> MarkReady(
        MediaAsset asset,
        MediaStorageObject storage,
        DateTime utcNow)
    {
        if (asset.Status == MediaStatus.PendingUpload)
        {
            UnitResult<Error> beginResult = asset.BeginUpload(utcNow);
            if (beginResult.IsFailure)
                return beginResult.Error;
        }

        return asset.MarkReady(storage, utcNow);
    }

    private async Task<Result<ContentChecksum, Error>> ResolveChecksumAsync(
        StoredObjectMetadata metadata,
        MediaStorageLocation location,
        CancellationToken cancellationToken)
    {
        Result<ContentChecksum, Error>? checksum = TryParseChecksum(metadata.ChecksumSha256);
        if (checksum is not null)
            return checksum.Value;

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
