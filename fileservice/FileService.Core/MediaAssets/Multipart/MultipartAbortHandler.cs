using CSharpFunctionalExtensions;
using FileService.Core.Storage;
using FileService.Domain;
using FileService.Domain.MediaAssets;
using Microsoft.Extensions.Logging;
using Shared.Core.Abstractions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.MediaAssets.Multipart;

public sealed class MultipartAbortHandler
    : ICommandHandler<MultipartAbortResponse, MultipartAbortCommand>
{
    private readonly IMediaAssetsRepository _repository;
    private readonly IMediaStorageLocationFactory _locationFactory;
    private readonly IObjectStorage _objectStorage;
    private readonly ILogger<MultipartAbortHandler> _logger;

    public MultipartAbortHandler(
        IMediaAssetsRepository repository,
        IMediaStorageLocationFactory locationFactory,
        IObjectStorage objectStorage,
        ILogger<MultipartAbortHandler> logger)
    {
        _repository = repository;
        _locationFactory = locationFactory;
        _objectStorage = objectStorage;
        _logger = logger;
    }

    public async Task<Result<MultipartAbortResponse, Errors>> ExecuteAsync(
        MultipartAbortCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.MediaAssetId == Guid.Empty)
            return FileErrors.InvalidAssetId().ToErrors();

        Result<MediaAsset?, Error> assetResult = await _repository
            .GetByIdAsync(new MediaAssetId(command.MediaAssetId), cancellationToken)
            .ConfigureAwait(false);

        if (assetResult.IsFailure)
            return assetResult.Error.ToErrors();

        MediaAsset? asset = assetResult.Value;

        if (asset is null)
            return FileErrors.AssetNotFound(command.MediaAssetId).ToErrors();

        if (asset.Status == MediaStatus.Deleted)
            return new MultipartAbortResponse(asset.Id.Value, asset.Status.ToString());

        if (asset.Status is not (MediaStatus.PendingUpload or MediaStatus.Uploading or MediaStatus.Failed or MediaStatus.Expired))
            return FileErrors.MultipartStatusConflict(asset.Status).ToErrors();

        UnitResult<Error> verifyResult = asset.VerifyMultipartUpload(command.UploadId);
        if (verifyResult.IsFailure)
            return verifyResult.Error.ToErrors();

        Result<MediaStorageLocation, Error> locationResult = _locationFactory.Create(asset);
        if (locationResult.IsFailure)
            return locationResult.Error.ToErrors();

        MediaStorageLocation location = locationResult.Value;

        await AbortStorageAsync(location, asset.UploadId!, cancellationToken).ConfigureAwait(false);

        UnitResult<Error> deleteResult = asset.Delete(DateTime.UtcNow);
        if (deleteResult.IsFailure)
            return deleteResult.Error.ToErrors();

        UnitResult<Error> saveResult = await _repository
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

        if (saveResult.IsFailure)
            return saveResult.Error.ToErrors();

        return new MultipartAbortResponse(asset.Id.Value, asset.Status.ToString());
    }

    private async Task AbortStorageAsync(
        MediaStorageLocation location,
        string uploadId,
        CancellationToken cancellationToken)
    {
        UnitResult<Error> abortResult = await _objectStorage
            .AbortMultipartUploadAsync(location.Bucket, location.Key, uploadId, cancellationToken)
            .ConfigureAwait(false);

        if (abortResult.IsFailure)
        {
            _logger.LogWarning(
                "Failed to abort multipart upload {UploadId}: {Error}",
                uploadId,
                abortResult.Error.Message);
        }

        UnitResult<Error> deleteResult = await _objectStorage
            .DeleteObjectAsync(location.Bucket, location.Key, cancellationToken)
            .ConfigureAwait(false);

        if (deleteResult.IsFailure)
        {
            _logger.LogWarning(
                "Failed to delete multipart object {Key}: {Error}",
                location.Key.Value,
                deleteResult.Error.Message);
        }
    }
}
