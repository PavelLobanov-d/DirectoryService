using Amazon.S3;
using Amazon.S3.Model;
using CSharpFunctionalExtensions;
using FileService.Core.Storage;
using FileService.Domain.MediaAssets.Storage;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shared.Kernel.ErrorsShared;

namespace FileService.Infrastructure.S3.Health;

public sealed class S3HealthCheck : IHealthCheck
{
    private readonly IAmazonS3 _s3Client;
    private readonly IStorageBucketResolver _bucketResolver;
    private readonly S3Options _options;
    private readonly ILogger<S3HealthCheck> _logger;

    public S3HealthCheck(
        S3ClientSet s3Clients,
        IStorageBucketResolver bucketResolver,
        IOptions<S3Options> options,
        ILogger<S3HealthCheck> logger)
    {
        ArgumentNullException.ThrowIfNull(s3Clients);

        _s3Client = s3Clients.StorageClient;
        _bucketResolver = bucketResolver;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyCollection<BucketName>, Error> buckets = _bucketResolver.ResolveAll();
        if (buckets.IsFailure)
        {
            return HealthCheckResult.Unhealthy(buckets.Error.Message);
        }

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(TimeSpan.FromSeconds(_options.HealthCheckTimeoutSeconds));

        try
        {
            foreach (BucketName bucket in buckets.Value)
            {
                await _s3Client
                    .HeadBucketAsync(new HeadBucketRequest { BucketName = bucket.Value }, timeoutSource.Token)
                    .ConfigureAwait(false);
            }

            return HealthCheckResult.Healthy("Object storage is available.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("Object storage health check timed out.");
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Object storage health check failed.");
            return HealthCheckResult.Unhealthy("Object storage is unavailable.", exception);
        }
    }
}
