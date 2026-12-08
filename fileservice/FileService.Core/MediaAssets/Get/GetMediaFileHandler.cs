using CSharpFunctionalExtensions;
using FileService.Core.Storage;
using FileService.Domain;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using Shared.Core.Abstractions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.MediaAssets.Get;

public sealed class GetMediaFileHandler : ICommandHandler<MediaFileResponse, GetMediaFileQuery>
{
    private const string DownloadMethod = "GET";

    private readonly IMediaAssetsRepository _repository;
    private readonly IStorageBucketResolver _bucketResolver;
    private readonly IObjectStorage _objectStorage;

    public GetMediaFileHandler(
        IMediaAssetsRepository repository,
        IStorageBucketResolver bucketResolver,
        IObjectStorage objectStorage)
    {
        _repository = repository;
        _bucketResolver = bucketResolver;
        _objectStorage = objectStorage;
    }

    public async Task<Result<MediaFileResponse, Errors>> ExecuteAsync(
        GetMediaFileQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.FileId == Guid.Empty)
            return FileErrors.InvalidAssetId().ToErrors();

        Result<MediaAsset?, Error> assetResult = await _repository
            .GetByIdAsync(new MediaAssetId(query.FileId), cancellationToken)
            .ConfigureAwait(false);

        if (assetResult.IsFailure)
            return assetResult.Error.ToErrors();

        MediaAsset? asset = assetResult.Value;

        if (asset is null || asset.Status == MediaStatus.Deleted)
            return FileErrors.AssetNotFound(query.FileId).ToErrors();

        if (asset.Status != MediaStatus.Ready || asset.Storage is null)
            return FileErrors.DownloadNotReady(asset.Status).ToErrors();

        Result<BucketName, Error> bucketResult = _bucketResolver.Resolve(asset.Purpose);
        if (bucketResult.IsFailure)
            return bucketResult.Error.ToErrors();

        StorageKey storageKey = asset.Storage.StorageKey;

        Result<PresignedUrl, Error> downloadUrlResult = await _objectStorage
            .GenerateDownloadUrlAsync(bucketResult.Value, storageKey, null, cancellationToken)
            .ConfigureAwait(false);

        if (downloadUrlResult.IsFailure)
            return downloadUrlResult.Error.ToErrors();

        PresignedUrl downloadUrl = downloadUrlResult.Value;

        return new MediaFileResponse(
            asset.Id.Value,
            asset.OriginalFileName.Value,
            asset.Status.ToString(),
            asset.Storage.ContentType.Value,
            asset.Storage.Size.Value,
            downloadUrl.Url,
            DownloadMethod,
            downloadUrl.ExpiresAtUtc);
    }
}
