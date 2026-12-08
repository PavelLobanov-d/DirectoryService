using System.Buffers;
using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using Amazon.S3;
using Amazon.S3.Model;
using CSharpFunctionalExtensions;
using FileService.Core.Storage;
using FileService.Domain;
using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shared.Kernel.ErrorsShared;

namespace FileService.Infrastructure.S3;

public sealed class S3ObjectStorage : IObjectStorage
{
    private const int MaxUrlLifetimeDays = 7;

    private readonly IAmazonS3 _s3Client;
    private readonly IAmazonS3 _presignClient;
    private readonly S3Options _options;
    private readonly ObjectStorageOptions _storageOptions;
    private readonly ILogger<S3ObjectStorage> _logger;
    private readonly ConcurrentDictionary<string, byte> _initializedBuckets = new(StringComparer.Ordinal);

    public S3ObjectStorage(
        S3ClientSet s3Clients,
        IOptions<S3Options> s3Options,
        IOptions<ObjectStorageOptions> storageOptions,
        ILogger<S3ObjectStorage> logger)
    {
        ArgumentNullException.ThrowIfNull(s3Clients);
        ArgumentNullException.ThrowIfNull(s3Options);
        ArgumentNullException.ThrowIfNull(storageOptions);
        ArgumentNullException.ThrowIfNull(logger);

        _s3Client = s3Clients.StorageClient;
        _presignClient = s3Clients.PresignClient;
        _options = s3Options.Value;
        _storageOptions = storageOptions.Value;
        _logger = logger;
    }

    public async Task<UnitResult<Error>> EnsureBucketAsync(
        BucketName bucketName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bucketName);

        if (_initializedBuckets.ContainsKey(bucketName.Value))
        {
            return UnitResult.Success<Error>();
        }

        try
        {
            await _s3Client
                .HeadBucketAsync(new HeadBucketRequest { BucketName = bucketName.Value }, cancellationToken)
                .ConfigureAwait(false);

            _initializedBuckets.TryAdd(bucketName.Value, 0);
            return UnitResult.Success<Error>();
        }
        catch (AmazonS3Exception exception) when (IsNotFound(exception))
        {
            return await CreateBucketAsync(bucketName, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to check bucket {Bucket}.", bucketName.Value);
            return S3ErrorMapper.ToError(exception);
        }
    }

    public async Task<Result<PresignedUrl, Error>> GenerateUploadUrlAsync(
        BucketName bucketName,
        StorageKey key,
        MimeType contentType,
        TimeSpan? lifetime = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bucketName);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(contentType);

        TimeSpan actualLifetime = lifetime ?? _storageOptions.UploadUrlLifetime;
        if (!IsValidLifetime(actualLifetime))
        {
            return FileErrors.UrlLifetimeInvalid(actualLifetime);
        }

        UnitResult<Error> ensureResult = await EnsureBucketAsync(bucketName, cancellationToken)
            .ConfigureAwait(false);

        if (ensureResult.IsFailure)
        {
            return ensureResult.Error;
        }

        try
        {
            DateTime expiresAt = DateTime.UtcNow.Add(actualLifetime);

            var request = new GetPreSignedUrlRequest
            {
                BucketName = bucketName.Value,
                Key = key.Value,
                Verb = HttpVerb.PUT,
                ContentType = contentType.Value,
                Expires = expiresAt,
                Protocol = _options.ShouldUseSslFor(_options.EffectivePublicEndpoint)
                    ? Protocol.HTTPS
                    : Protocol.HTTP,
            };

            string publicUrl = await _presignClient.GetPreSignedURLAsync(request).ConfigureAwait(false);

            return new PresignedUrl(publicUrl, expiresAt);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Failed to generate upload URL for bucket {Bucket} and key {Key}.",
                bucketName.Value,
                key.Value);

            return S3ErrorMapper.ToError(exception);
        }
    }

    public async Task<Result<PresignedUrl, Error>> GenerateDownloadUrlAsync(
        BucketName bucketName,
        StorageKey key,
        TimeSpan? lifetime = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bucketName);
        ArgumentNullException.ThrowIfNull(key);

        TimeSpan actualLifetime = lifetime ?? _storageOptions.DownloadUrlLifetime;
        if (!IsValidLifetime(actualLifetime))
        {
            return FileErrors.UrlLifetimeInvalid(actualLifetime);
        }

        try
        {
            DateTime expiresAt = DateTime.UtcNow.Add(actualLifetime);

            var request = new GetPreSignedUrlRequest
            {
                BucketName = bucketName.Value,
                Key = key.Value,
                Verb = HttpVerb.GET,
                Expires = expiresAt,
                Protocol = _options.ShouldUseSslFor(_options.EffectivePublicEndpoint)
                    ? Protocol.HTTPS
                    : Protocol.HTTP,
            };

            string publicUrl = await _presignClient.GetPreSignedURLAsync(request).ConfigureAwait(false);

            return new PresignedUrl(publicUrl, expiresAt);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Failed to generate download URL for bucket {Bucket} and key {Key}.",
                bucketName.Value,
                key.Value);

            return S3ErrorMapper.ToError(exception);
        }
    }

    public async Task<Result<StoredObjectMetadata, Error>> GetObjectMetadataAsync(
        BucketName bucketName,
        StorageKey key,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bucketName);
        ArgumentNullException.ThrowIfNull(key);

        try
        {
            var request = new GetObjectMetadataRequest
            {
                BucketName = bucketName.Value,
                Key = key.Value,
                ChecksumMode = ChecksumMode.ENABLED,
            };

            GetObjectMetadataResponse response = await _s3Client
                .GetObjectMetadataAsync(request, cancellationToken)
                .ConfigureAwait(false);

            Result<MimeType, Error> contentType = MimeType.Create(response.ContentType);
            if (contentType.IsFailure)
            {
                return contentType.Error;
            }

            if (string.IsNullOrWhiteSpace(response.ETag))
            {
                return FileErrors.MetadataInvalid("ETag отсутствует");
            }

            DateTime lastModified = response.LastModified?.ToUniversalTime() ?? DateTime.UtcNow;

            return new StoredObjectMetadata(
                key,
                response.ContentLength,
                contentType.Value,
                response.ETag,
                lastModified,
                response.ChecksumSHA256);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Failed to read metadata for bucket {Bucket} and key {Key}.",
                bucketName.Value,
                key.Value);

            return S3ErrorMapper.ToError(exception);
        }
    }

    public async Task<Result<string, Error>> ComputeContentSha256Async(
        BucketName bucketName,
        StorageKey key,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bucketName);
        ArgumentNullException.ThrowIfNull(key);

        try
        {
            var request = new GetObjectRequest
            {
                BucketName = bucketName.Value,
                Key = key.Value,
            };

            using GetObjectResponse response = await _s3Client
                .GetObjectAsync(request, cancellationToken)
                .ConfigureAwait(false);

            using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = ArrayPool<byte>.Shared.Rent(81920);

            try
            {
                int read;
                while ((read = await response.ResponseStream
                           .ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)
                           .ConfigureAwait(false)) > 0)
                {
                    hash.AppendData(buffer, 0, read);
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Failed to compute SHA-256 for bucket {Bucket} and key {Key}.",
                bucketName.Value,
                key.Value);

            return S3ErrorMapper.ToError(exception);
        }
    }

    public async Task<UnitResult<Error>> DeleteObjectAsync(
        BucketName bucketName,
        StorageKey key,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bucketName);
        ArgumentNullException.ThrowIfNull(key);

        try
        {
            var request = new DeleteObjectRequest
            {
                BucketName = bucketName.Value,
                Key = key.Value,
            };

            await _s3Client.DeleteObjectAsync(request, cancellationToken).ConfigureAwait(false);

            return UnitResult.Success<Error>();
        }
        catch (AmazonS3Exception exception) when (IsNotFound(exception))
        {
            return UnitResult.Success<Error>();
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Failed to delete object with bucket {Bucket} and key {Key}.",
                bucketName.Value,
                key.Value);

            return S3ErrorMapper.ToError(exception);
        }
    }

    private async Task<UnitResult<Error>> CreateBucketAsync(
        BucketName bucketName,
        CancellationToken cancellationToken)
    {
        try
        {
            var request = new PutBucketRequest
            {
                BucketName = bucketName.Value,
                UseClientRegion = true,
            };

            await _s3Client.PutBucketAsync(request, cancellationToken).ConfigureAwait(false);

            _initializedBuckets.TryAdd(bucketName.Value, 0);
            _logger.LogInformation("Created bucket {Bucket}.", bucketName.Value);

            return UnitResult.Success<Error>();
        }
        catch (AmazonS3Exception exception) when (exception.ErrorCode is "BucketAlreadyOwnedByYou" or "BucketAlreadyExists")
        {
            _initializedBuckets.TryAdd(bucketName.Value, 0);
            return UnitResult.Success<Error>();
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to create bucket {Bucket}.", bucketName.Value);
            return FileErrors.BucketInitializationFailed(bucketName.Value, exception.Message);
        }
    }

    private static bool IsNotFound(AmazonS3Exception exception) =>
        exception.StatusCode == HttpStatusCode.NotFound ||
        exception.ErrorCode is "NoSuchBucket" or "NoSuchKey" or "NotFound";

    private static bool IsValidLifetime(TimeSpan lifetime) =>
        lifetime > TimeSpan.Zero && lifetime <= TimeSpan.FromDays(MaxUrlLifetimeDays);
}
