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
    private const string ObjectNotFoundCode = "storage.object.not_found";
    private const string MultipartUploadNotFoundCode = "media.multipart.upload_not_found";

    private readonly IMediaAssetsRepository _repository;
    private readonly IMediaStorageLocationFactory _locationFactory;
    private readonly IObjectStorage _objectStorage;
    private readonly MediaCompletionService _completionService;
    private readonly ILogger<MultipartCompleteHandler> _logger;

    public MultipartCompleteHandler(
        IMediaAssetsRepository repository,
        IMediaStorageLocationFactory locationFactory,
        IObjectStorage objectStorage,
        MediaCompletionService completionService,
        ILogger<MultipartCompleteHandler> logger)
    {
        _repository = repository;
        _locationFactory = locationFactory;
        _objectStorage = objectStorage;
        _completionService = completionService;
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

        Error? statusError = MediaCompletionService.ValidateStatus(asset, command.MediaAssetId);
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

        Result<StoredObjectMetadata, Error> metadataResult = await ResolveMetadataAsync(
                completeResult,
                location,
                cancellationToken)
            .ConfigureAwait(false);

        if (metadataResult.IsFailure)
            return metadataResult.Error.ToErrors();

        DateTime utcNow = DateTime.UtcNow;

        Result<MediaStorageObject, Error> storageResult = await _completionService
            .CreateStorageObjectAsync(asset, location, metadataResult.Value, utcNow, cancellationToken)
            .ConfigureAwait(false);

        if (storageResult.IsFailure)
        {
            await CleanupObjectAsync(location, cancellationToken).ConfigureAwait(false);
            return storageResult.Error.ToErrors();
        }

        UnitResult<Error> readyResult = MediaCompletionService.MarkReady(asset, storageResult.Value, utcNow);
        if (readyResult.IsFailure)
        {
            await FailAsync(asset, readyResult.Error, cancellationToken).ConfigureAwait(false);
            await CleanupObjectAsync(location, cancellationToken).ConfigureAwait(false);
            return readyResult.Error.ToErrors();
        }

        UnitResult<Error> saveResult = await _completionService
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

        if (saveResult.IsFailure)
        {
            _logger.LogError(
                "Multipart upload {UploadId} for asset {AssetId} is completed in storage, but the database update failed. A retry can recover the state.",
                asset.UploadId,
                asset.Id.Value);

            return FileErrors.CompletionPersistencePending().ToErrors();
        }

        return new MultipartCompleteResponse(asset.Id.Value);
    }

    private async Task<Result<StoredObjectMetadata, Error>> ResolveMetadataAsync(
        UnitResult<Error> completeResult,
        MediaStorageLocation location,
        CancellationToken cancellationToken)
    {
        if (completeResult.IsFailure &&
            !string.Equals(completeResult.Error.Code, MultipartUploadNotFoundCode, StringComparison.Ordinal))
        {
            return completeResult.Error;
        }

        Result<StoredObjectMetadata, Error> metadataResult = await _completionService
            .ReadMetadataAsync(location, cancellationToken)
            .ConfigureAwait(false);

        if (metadataResult.IsFailure)
        {
            if (completeResult.IsFailure &&
                string.Equals(metadataResult.Error.Code, ObjectNotFoundCode, StringComparison.Ordinal))
            {
                return completeResult.Error;
            }

            return metadataResult.Error;
        }

        if (completeResult.IsFailure)
        {
            _logger.LogWarning(
                "Multipart upload was already completed in storage for key {Key}. Recovering database state.",
                location.Key.Value);
        }

        return metadataResult;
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

        UnitResult<Error> saveResult = await _completionService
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
