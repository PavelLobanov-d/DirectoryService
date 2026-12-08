using CSharpFunctionalExtensions;
using FileService.Core.Storage;
using FileService.Domain.MediaAssets.Storage;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shared.Kernel.ErrorsShared;

namespace FileService.Infrastructure.S3;

internal sealed class S3BucketInitializer : IHostedService
{
    private readonly IObjectStorage _objectStorage;
    private readonly IStorageBucketResolver _bucketResolver;
    private readonly ILogger<S3BucketInitializer> _logger;

    public S3BucketInitializer(
        IObjectStorage objectStorage,
        IStorageBucketResolver bucketResolver,
        ILogger<S3BucketInitializer> logger)
    {
        _objectStorage = objectStorage;
        _bucketResolver = bucketResolver;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        Result<IReadOnlyCollection<BucketName>, Error> buckets = _bucketResolver.ResolveAll();
        if (buckets.IsFailure)
        {
            _logger.LogError(
                "Object storage buckets are misconfigured: {Error}",
                buckets.Error.Message);

            return;
        }

        foreach (BucketName bucket in buckets.Value)
        {
            UnitResult<Error> result = await _objectStorage
                .EnsureBucketAsync(bucket, cancellationToken)
                .ConfigureAwait(false);

            if (result.IsFailure)
            {
                _logger.LogError(
                    "Failed to initialize bucket {Bucket}: {Error}",
                    bucket.Value,
                    result.Error.Message);
            }
            else
            {
                _logger.LogInformation("Bucket {Bucket} is ready.", bucket.Value);
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
