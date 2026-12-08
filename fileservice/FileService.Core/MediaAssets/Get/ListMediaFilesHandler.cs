using CSharpFunctionalExtensions;
using FileService.Core.Storage;
using FileService.Domain;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;
using Microsoft.Extensions.Logging;
using Shared.Core.Abstractions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.MediaAssets.Get;

public sealed class ListMediaFilesHandler
    : ICommandHandler<IReadOnlyList<MediaFileResponse>, ListMediaFilesQuery>
{
    private const int MaximumPage = 1_000_000;
    private const int MaximumPageSize = 100;

    private readonly IMediaAssetsRepository _repository;
    private readonly IStorageBucketResolver _bucketResolver;
    private readonly IObjectStorage _objectStorage;
    private readonly ILogger<ListMediaFilesHandler> _logger;

    public ListMediaFilesHandler(
        IMediaAssetsRepository repository,
        IStorageBucketResolver bucketResolver,
        IObjectStorage objectStorage,
        ILogger<ListMediaFilesHandler> logger)
    {
        _repository = repository;
        _bucketResolver = bucketResolver;
        _objectStorage = objectStorage;
        _logger = logger;
    }

    public async Task<Result<IReadOnlyList<MediaFileResponse>, Errors>> ExecuteAsync(
        ListMediaFilesQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.TargetEntityType) ||
            query.TargetEntityId is null ||
            query.TargetEntityId == Guid.Empty)
        {
            return FileErrors.InvalidTarget().ToErrors();
        }

        if (query.Page is < 1 or > MaximumPage ||
            query.PageSize is < 1 or > MaximumPageSize)
        {
            return FileErrors.PaginationInvalid().ToErrors();
        }

        Result<ExternalEntityType, Error> typeResult = ExternalEntityType.Create(query.TargetEntityType);
        if (typeResult.IsFailure)
            return typeResult.Error.ToErrors();

        int skip = (query.Page - 1) * query.PageSize;

        Result<IReadOnlyList<MediaAsset>, Error> assetsResult = await _repository
            .GetReadyByTargetAsync(
                typeResult.Value.Value,
                query.TargetEntityId.Value,
                skip,
                query.PageSize,
                cancellationToken)
            .ConfigureAwait(false);

        if (assetsResult.IsFailure)
            return assetsResult.Error.ToErrors();

        var responses = new List<MediaFileResponse>(assetsResult.Value.Count);

        foreach (MediaAsset asset in assetsResult.Value)
        {
            Result<PresignedUrl, Error> downloadUrlResult = await CreateDownloadUrlAsync(asset, cancellationToken)
                .ConfigureAwait(false);

            if (downloadUrlResult.IsFailure)
            {
                _logger.LogWarning(
                    "Failed to create content URL for asset {AssetId} in list: {Error}",
                    asset.Id.Value,
                    downloadUrlResult.Error.Message);

                responses.Add(MediaFileResponseFactory.Create(asset, downloadUrl: null));
                continue;
            }

            responses.Add(MediaFileResponseFactory.Create(asset, downloadUrlResult.Value));
        }

        return responses;
    }

    private async Task<Result<PresignedUrl, Error>> CreateDownloadUrlAsync(
        MediaAsset asset,
        CancellationToken cancellationToken)
    {
        if (asset.Storage is null)
            return FileErrors.DownloadNotReady(asset.Status);

        Result<BucketName, Error> bucketResult = _bucketResolver.Resolve(asset.Purpose);
        if (bucketResult.IsFailure)
            return bucketResult.Error;

        StorageKey storageKey = asset.Storage.StorageKey;

        return await _objectStorage
            .GenerateDownloadUrlAsync(bucketResult.Value, storageKey, null, cancellationToken)
            .ConfigureAwait(false);
    }
}
