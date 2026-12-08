using CSharpFunctionalExtensions;
using FileService.Core.Storage;
using FileService.Domain;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.MediaAssets;

public sealed class MediaCompletionService
{
    private readonly IMediaAssetsRepository _repository;
    private readonly MediaStorageObjectFactory _storageObjectFactory;

    public MediaCompletionService(
        IMediaAssetsRepository repository,
        MediaStorageObjectFactory storageObjectFactory)
    {
        _repository = repository;
        _storageObjectFactory = storageObjectFactory;
    }

    public static Error? ValidateStatus(MediaAsset? asset, Guid fileId)
    {
        if (asset is null || asset.Status == MediaStatus.Deleted)
            return FileErrors.AssetNotFound(fileId);

        if (asset.Status == MediaStatus.Ready)
            return FileErrors.CompletionAlreadyDone(fileId);

        if (asset.Status is not (MediaStatus.PendingUpload or MediaStatus.Uploading))
            return FileErrors.CompletionStatusConflict(asset.Status);

        return null;
    }

    public Task<Result<StoredObjectMetadata, Error>> ReadMetadataAsync(
        MediaStorageLocation location,
        CancellationToken cancellationToken) =>
        _storageObjectFactory.ReadMetadataAsync(location, cancellationToken);

    public Task<Result<MediaStorageObject, Error>> CreateStorageObjectAsync(
        MediaAsset asset,
        MediaStorageLocation location,
        StoredObjectMetadata metadata,
        DateTime utcNow,
        CancellationToken cancellationToken) =>
        _storageObjectFactory.CreateAsync(asset, location, metadata, utcNow, cancellationToken);

    public static UnitResult<Error> MarkReady(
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

    public Task<UnitResult<Error>> SaveChangesAsync(CancellationToken cancellationToken) =>
        _repository.SaveChangesAsync(cancellationToken);
}
