using CSharpFunctionalExtensions;
using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.Storage;

public interface IObjectStorage
{
    Task<UnitResult<Error>> EnsureBucketAsync(
        BucketName bucketName,
        CancellationToken cancellationToken = default);

    Task<Result<PresignedUrl, Error>> GenerateUploadUrlAsync(
        BucketName bucketName,
        StorageKey key,
        MimeType contentType,
        TimeSpan? lifetime = null,
        CancellationToken cancellationToken = default);

    Task<Result<PresignedUrl, Error>> GenerateDownloadUrlAsync(
        BucketName bucketName,
        StorageKey key,
        TimeSpan? lifetime = null,
        CancellationToken cancellationToken = default);

    Task<Result<StoredObjectMetadata, Error>> GetObjectMetadataAsync(
        BucketName bucketName,
        StorageKey key,
        CancellationToken cancellationToken = default);

    Task<Result<string, Error>> ComputeContentSha256Async(
        BucketName bucketName,
        StorageKey key,
        CancellationToken cancellationToken = default);

    Task<Result<MultipartUploadSession, Error>> StartMultipartUploadAsync(
        BucketName bucketName,
        StorageKey key,
        MimeType contentType,
        CancellationToken cancellationToken = default);

    Task<Result<PresignedUrl, Error>> GenerateUploadPartUrlAsync(
        BucketName bucketName,
        StorageKey key,
        string uploadId,
        int partNumber,
        TimeSpan? lifetime = null,
        CancellationToken cancellationToken = default);

    Task<UnitResult<Error>> CompleteMultipartUploadAsync(
        BucketName bucketName,
        StorageKey key,
        string uploadId,
        IReadOnlyCollection<MultipartUploadPartETag> parts,
        CancellationToken cancellationToken = default);

    Task<UnitResult<Error>> AbortMultipartUploadAsync(
        BucketName bucketName,
        StorageKey key,
        string uploadId,
        CancellationToken cancellationToken = default);

    Task<UnitResult<Error>> DeleteObjectAsync(
        BucketName bucketName,
        StorageKey key,
        CancellationToken cancellationToken = default);
}
