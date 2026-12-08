using CSharpFunctionalExtensions;
using FileService.Core.Storage;
using FileService.Domain;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using Shared.Core.Abstractions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.MediaAssets.Upload;

public sealed class CompleteUploadHandler : ICommandHandler<CompleteUploadResponse, CompleteUploadCommand>
{
    private const string ObjectNotFoundCode = "storage.object.not_found";
    private const string BucketNotFoundCode = "storage.bucket.not_found";

    private readonly IMediaAssetsRepository _repository;
    private readonly IMediaStorageLocationFactory _locationFactory;
    private readonly MediaCompletionService _completionService;

    public CompleteUploadHandler(
        IMediaAssetsRepository repository,
        IMediaStorageLocationFactory locationFactory,
        MediaCompletionService completionService)
    {
        _repository = repository;
        _locationFactory = locationFactory;
        _completionService = completionService;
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

        Error? statusError = MediaCompletionService.ValidateStatus(asset, command.FileId);
        if (statusError is not null)
            return statusError.ToErrors();

        if (asset!.IsMultipartUpload)
            return FileErrors.MultipartCompletionRequired().ToErrors();

        Result<MediaStorageLocation, Error> locationResult = _locationFactory.Create(asset);
        if (locationResult.IsFailure)
            return locationResult.Error.ToErrors();

        MediaStorageLocation location = locationResult.Value;

        Result<StoredObjectMetadata, Error> metadataResult = await _completionService
            .ReadMetadataAsync(location, cancellationToken)
            .ConfigureAwait(false);

        if (metadataResult.IsFailure)
        {
            if (metadataResult.Error.Code is ObjectNotFoundCode or BucketNotFoundCode)
                return FileErrors.UploadNotFound(command.FileId).ToErrors();

            return metadataResult.Error.ToErrors();
        }

        DateTime utcNow = DateTime.UtcNow;

        Result<MediaStorageObject, Error> storageResult = await _completionService
            .CreateStorageObjectAsync(asset, location, metadataResult.Value, utcNow, cancellationToken)
            .ConfigureAwait(false);

        if (storageResult.IsFailure)
            return storageResult.Error.ToErrors();

        UnitResult<Error> readyResult = MediaCompletionService.MarkReady(asset, storageResult.Value, utcNow);

        if (readyResult.IsFailure)
            return readyResult.Error.ToErrors();

        UnitResult<Error> saveResult = await _completionService
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

        if (saveResult.IsFailure)
            return FileErrors.CompletionPersistencePending().ToErrors();

        MediaStorageObject storage = storageResult.Value;

        return new CompleteUploadResponse(
            asset.Id.Value,
            asset.Status.ToString(),
            storage.Size.Value,
            storage.ContentType.Value,
            storage.StorageKey.Value,
            storage.ETag.Value,
            storage.Checksum.Value,
            utcNow);
    }
}
