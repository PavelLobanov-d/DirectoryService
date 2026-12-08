using System.Collections.Concurrent;
using CSharpFunctionalExtensions;
using FileService.Core.Options;
using FileService.Core.Storage;
using FileService.Domain.MediaAssets;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shared.Core.Abstractions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.MediaAssets.Multipart;

public sealed class MultipartStartHandler
    : ICommandHandler<MultipartStartResponse, MultipartStartCommand>
{
    private const int MaxParallelPartUrlRequests = 8;

    private readonly IMediaAssetsRepository _repository;
    private readonly IOptions<MediaOptions> _mediaOptions;
    private readonly IMediaStorageLocationFactory _locationFactory;
    private readonly IObjectStorage _objectStorage;
    private readonly ILogger<MultipartStartHandler> _logger;

    public MultipartStartHandler(
        IMediaAssetsRepository repository,
        IOptions<MediaOptions> mediaOptions,
        IMediaStorageLocationFactory locationFactory,
        IObjectStorage objectStorage,
        ILogger<MultipartStartHandler> logger)
    {
        _repository = repository;
        _mediaOptions = mediaOptions;
        _locationFactory = locationFactory;
        _objectStorage = objectStorage;
        _logger = logger;
    }

    public async Task<Result<MultipartStartResponse, Errors>> ExecuteAsync(
        MultipartStartCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<MediaAsset, Error> assetResult = MediaAssetFactory.Create(
            command.Purpose,
            command.OriginalFileName,
            command.ContentType,
            command.SizeBytes,
            command.UploadedBy,
            command.TargetEntityType,
            command.TargetEntityId,
            command.IsTemporary,
            _mediaOptions.Value.TemporaryLifetime,
            DateTime.UtcNow);

        if (assetResult.IsFailure)
            return assetResult.Error.ToErrors();

        MediaAsset asset = assetResult.Value;

        Result<MultipartUploadPlan, Error> planResult = MultipartPartSizeCalculator.Calculate(asset.Size.Value);
        if (planResult.IsFailure)
            return planResult.Error.ToErrors();

        MultipartUploadPlan plan = planResult.Value;

        Result<MediaStorageLocation, Error> locationResult = _locationFactory.Create(asset);
        if (locationResult.IsFailure)
            return locationResult.Error.ToErrors();

        MediaStorageLocation location = locationResult.Value;

        Result<MultipartUploadSession, Error> startResult = await _objectStorage
            .StartMultipartUploadAsync(location.Bucket, location.Key, asset.ContentType, cancellationToken)
            .ConfigureAwait(false);

        if (startResult.IsFailure)
            return startResult.Error.ToErrors();

        string uploadId = startResult.Value.UploadId;

        UnitResult<Error> attachResult = asset.AttachMultipartUpload(
            uploadId,
            plan.ChunkSizeBytes,
            plan.PartCount,
            DateTime.UtcNow);

        if (attachResult.IsFailure)
        {
            await AbortAsync(location, uploadId, cancellationToken).ConfigureAwait(false);
            return attachResult.Error.ToErrors();
        }

        Result<MultipartUploadPart[], Error> partsResult = await GeneratePartsAsync(
                location,
                uploadId,
                plan.PartCount,
                cancellationToken)
            .ConfigureAwait(false);

        if (partsResult.IsFailure)
        {
            await AbortAsync(location, uploadId, cancellationToken).ConfigureAwait(false);
            return partsResult.Error.ToErrors();
        }

        UnitResult<Error> addResult = await _repository.AddAsync(asset, cancellationToken).ConfigureAwait(false);
        if (addResult.IsFailure)
        {
            await AbortAsync(location, uploadId, cancellationToken).ConfigureAwait(false);
            return addResult.Error.ToErrors();
        }

        UnitResult<Error> saveResult = await _repository
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

        if (saveResult.IsFailure)
        {
            await AbortAsync(location, uploadId, cancellationToken).ConfigureAwait(false);
            return saveResult.Error.ToErrors();
        }

        return new MultipartStartResponse(
            asset.Id.Value,
            uploadId,
            plan.ChunkSizeBytes,
            partsResult.Value);
    }

    private async Task<Result<MultipartUploadPart[], Error>> GeneratePartsAsync(
        MediaStorageLocation location,
        string uploadId,
        int partCount,
        CancellationToken cancellationToken)
    {
        var parts = new MultipartUploadPart[partCount];
        var errors = new ConcurrentQueue<Error>();
        int failed = 0;

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Min(MaxParallelPartUrlRequests, partCount),
            CancellationToken = cancellationToken,
        };

        await Parallel.ForEachAsync(
                Enumerable.Range(1, partCount),
                parallelOptions,
                async (partNumber, token) =>
                {
                    if (Volatile.Read(ref failed) != 0)
                        return;

                    Result<PresignedUrl, Error> urlResult = await _objectStorage
                        .GenerateUploadPartUrlAsync(location.Bucket, location.Key, uploadId, partNumber, null, token)
                        .ConfigureAwait(false);

                    if (urlResult.IsFailure)
                    {
                        Interlocked.Exchange(ref failed, 1);
                        errors.Enqueue(urlResult.Error);
                        return;
                    }

                    PresignedUrl url = urlResult.Value;
                    parts[partNumber - 1] = new MultipartUploadPart(partNumber, url.Url, url.ExpiresAtUtc);
                })
            .ConfigureAwait(false);

        if (errors.TryPeek(out Error? error))
            return error;

        return parts;
    }

    private async Task AbortAsync(
        MediaStorageLocation location,
        string uploadId,
        CancellationToken cancellationToken)
    {
        UnitResult<Error> result = await _objectStorage
            .AbortMultipartUploadAsync(location.Bucket, location.Key, uploadId, cancellationToken)
            .ConfigureAwait(false);

        if (result.IsFailure)
        {
            _logger.LogWarning(
                "Failed to abort multipart upload {UploadId}: {Error}",
                uploadId,
                result.Error.Message);
        }
    }
}
