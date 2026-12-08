using CSharpFunctionalExtensions;
using FileService.Core.Storage;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using Microsoft.Extensions.Logging;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.MediaAssets;

/// <summary>
/// Удаляет объект из хранилища по server-side ключу.
/// Очистка не отменяет доменное изменение статуса: отсутствие объекта считается успехом.
/// </summary>
public sealed class MediaStorageCleanupService
{
    private readonly IMediaStorageLocationFactory _locationFactory;
    private readonly IStorageBucketResolver _bucketResolver;
    private readonly IObjectStorage _objectStorage;
    private readonly ILogger<MediaStorageCleanupService> _logger;

    public MediaStorageCleanupService(
        IMediaStorageLocationFactory locationFactory,
        IStorageBucketResolver bucketResolver,
        IObjectStorage objectStorage,
        ILogger<MediaStorageCleanupService> logger)
    {
        _locationFactory = locationFactory;
        _bucketResolver = bucketResolver;
        _objectStorage = objectStorage;
        _logger = logger;
    }

    public async Task CleanupAsync(MediaAsset asset, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(asset);

        Result<MediaStorageLocation, Error> locationResult = ResolveLocation(asset);

        if (locationResult.IsFailure)
        {
            _logger.LogWarning(
                "Storage cleanup skipped for asset {AssetId}: {Error}",
                asset.Id.Value,
                locationResult.Error.Message);

            return;
        }

        MediaStorageLocation location = locationResult.Value;

        if (asset.UploadId is not null && asset.Status != MediaStatus.Ready)
        {
            UnitResult<Error> abortResult = await _objectStorage
                .AbortMultipartUploadAsync(location.Bucket, location.Key, asset.UploadId, cancellationToken)
                .ConfigureAwait(false);

            if (abortResult.IsFailure)
            {
                _logger.LogWarning(
                    "Failed to abort multipart upload {UploadId} for asset {AssetId}: {Error}",
                    asset.UploadId,
                    asset.Id.Value,
                    abortResult.Error.Message);
            }
        }

        UnitResult<Error> deleteResult = await _objectStorage
            .DeleteObjectAsync(location.Bucket, location.Key, cancellationToken)
            .ConfigureAwait(false);

        if (deleteResult.IsFailure)
        {
            _logger.LogWarning(
                "Storage cleanup failed for asset {AssetId}: {Error}",
                asset.Id.Value,
                deleteResult.Error.Message);
        }
    }

    private Result<MediaStorageLocation, Error> ResolveLocation(MediaAsset asset)
    {
        if (asset.Storage is null)
            return _locationFactory.Create(asset);

        Result<BucketName, Error> bucketResult = _bucketResolver.Resolve(asset.Purpose);

        return bucketResult.IsFailure
            ? bucketResult.Error
            : new MediaStorageLocation(bucketResult.Value, asset.Storage.StorageKey);
    }
}
