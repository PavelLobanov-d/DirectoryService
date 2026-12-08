using CSharpFunctionalExtensions;
using FileService.Core.Storage;
using FileService.Domain;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;
using Microsoft.Extensions.Logging;
using Shared.Core.Abstractions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.MediaAssets.Multipart;

public sealed class MultipartCompleteHandler
    : ICommandHandler<MultipartCompleteResponse, MultipartCompleteCommand>
{
    private readonly IMediaAssetsRepository _repository;
    private readonly IMediaStorageLocationFactory _locationFactory;
    private readonly IObjectStorage _objectStorage;
    private readonly MediaStorageObjectFactory _storageObjectFactory;
    private readonly ILogger<MultipartCompleteHandler> _logger;

    public MultipartCompleteHandler(
        IMediaAssetsRepository repository,
        IMediaStorageLocationFactory locationFactory,
        IObjectStorage objectStorage,
        MediaStorageObjectFactory storageObjectFactory,
        ILogger<MultipartCompleteHandler> logger)
    {
        _repository = repository;
        _locationFactory = locationFactory;
        _objectStorage = objectStorage;
        _storageObjectFactory = storageObjectFactory;
        _logger = logger;
    }

    public async Task<Result<MultipartCompleteResponse, Errors>> ExecuteAsync(
        MultipartCompleteCommand command,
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

        Error? statusError = ValidateStatus(asset, command.MediaAssetId);
        if (statusError is not null)
            return statusError.ToErrors();

        UnitResult<Error> verifyResult = asset!.VerifyMultipartUpload(command.UploadId);
        if (verifyResult.IsFailure)
            return verifyResult.Error.ToErrors();

        Error? partsError = ValidateParts(command.Parts, asset.UploadPartCount);
        if (partsError is not null)
            return partsError.ToErrors();

        Result<MediaStorageLocation, Error> locationResult = _locationFactory.Create(asset);
        if (locationResult.IsFailure)
            return locationResult.Error.ToErrors();

        MediaStorageLocation location = locationResult.Value;

        UnitResult<Error> completeResult = await _objectStorage
            .CompleteMultipartUploadAsync(
                location.Bucket,
                location.Key,
                asset.UploadId!,
                command.Parts,
                cancellationToken)
            .ConfigureAwait(false);

        if (completeResult.IsFailure)
            return completeResult.Error.ToErrors();

        Result<StoredObjectMetadata, Error> metadataResult = await _storageObjectFactory
            .ReadMetadataAsync(location, cancellationToken)
            .ConfigureAwait(false);

        if (metadataResult.IsFailure)
        {
            await CleanupObjectAsync(location, cancellationToken).ConfigureAwait(false);
            return metadataResult.Error.ToErrors();
        }

        DateTime utcNow = DateTime.UtcNow;

        Result<MediaStorageObject, Error> storageResult = await _storageObjectFactory
            .CreateAsync(asset, location, metadataResult.Value, utcNow, cancellationToken, forceFullChecksum: true)
            .ConfigureAwait(false);

        if (storageResult.IsFailure)
        {
            await CleanupObjectAsync(location, cancellationToken).ConfigureAwait(false);
            return storageResult.Error.ToErrors();
        }

        UnitResult<Error> readyResult = MarkReady(asset, storageResult.Value, utcNow);
        if (readyResult.IsFailure)
        {
            await FailAsync(asset, readyResult.Error, cancellationToken).ConfigureAwait(false);
            await CleanupObjectAsync(location, cancellationToken).ConfigureAwait(false);
            return readyResult.Error.ToErrors();
        }

        UnitResult<Error> saveResult = await _repository
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

        if (saveResult.IsFailure)
            return saveResult.Error.ToErrors();

        return new MultipartCompleteResponse(asset.Id.Value);
    }

    private static Error? ValidateStatus(MediaAsset? asset, Guid mediaAssetId)
    {
        if (asset is null || asset.Status == MediaStatus.Deleted)
            return FileErrors.AssetNotFound(mediaAssetId);

        if (asset.Status == MediaStatus.Ready)
            return FileErrors.CompletionAlreadyDone(mediaAssetId);

        if (asset.Status is not (MediaStatus.PendingUpload or MediaStatus.Uploading))
            return FileErrors.CompletionStatusConflict(asset.Status);

        return null;
    }

    private static Error? ValidateParts(
        IReadOnlyList<MultipartUploadPartETag>? parts,
        int? expectedPartCount)
    {
        if (expectedPartCount is null or < 1)
            return FileErrors.MultipartPartsInvalid("загрузка не содержит ожидаемых частей");

        if (parts is null || parts.Count == 0)
            return FileErrors.MultipartPartsInvalid("список частей пуст");

        if (parts.Count != expectedPartCount)
        {
            return FileErrors.MultipartPartsInvalid(
                $"ожидалось частей: {expectedPartCount}, получено: {parts.Count}");
        }

        var partNumbers = new HashSet<int>();

        foreach (MultipartUploadPartETag part in parts)
        {
            if (part.PartNumber < 1 || part.PartNumber > expectedPartCount)
                return FileErrors.MultipartPartsInvalid($"недопустимый номер части {part.PartNumber}");

            if (!partNumbers.Add(part.PartNumber))
                return FileErrors.MultipartPartsInvalid($"часть {part.PartNumber} передана повторно");

            if (string.IsNullOrWhiteSpace(part.ETag))
                return FileErrors.MultipartPartsInvalid($"ETag части {part.PartNumber} пуст");
        }

        if (partNumbers.Count != expectedPartCount)
            return FileErrors.MultipartPartsInvalid("набор частей неполный");

        return null;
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

    private async Task FailAsync(
        MediaAsset asset,
        Error error,
        CancellationToken cancellationToken)
    {
        Result<MediaFailureReason, Error> reasonResult = MediaFailureReason.Create(error.Message);
        if (reasonResult.IsFailure)
            return;

        UnitResult<Error> failResult = asset.MarkFailed(reasonResult.Value, DateTime.UtcNow);
        if (failResult.IsFailure)
            return;

        UnitResult<Error> saveResult = await _repository
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

        if (saveResult.IsFailure)
        {
            _logger.LogWarning(
                "Failed to persist multipart failure state for asset {AssetId}: {Error}",
                asset.Id.Value,
                saveResult.Error.Message);
        }
    }

    private async Task CleanupObjectAsync(
        MediaStorageLocation location,
        CancellationToken cancellationToken)
    {
        UnitResult<Error> deleteResult = await _objectStorage
            .DeleteObjectAsync(location.Bucket, location.Key, cancellationToken)
            .ConfigureAwait(false);

        if (deleteResult.IsFailure)
        {
            _logger.LogWarning(
                "Failed to clean up multipart object {Key}: {Error}",
                location.Key.Value,
                deleteResult.Error.Message);
        }
    }
}
