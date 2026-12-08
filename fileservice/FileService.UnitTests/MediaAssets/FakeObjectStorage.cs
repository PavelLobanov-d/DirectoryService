using CSharpFunctionalExtensions;
using FileService.Core.Storage;
using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;
using Shared.Kernel.ErrorsShared;

namespace FileService.UnitTests.MediaAssets;

internal sealed class FakeObjectStorage : IObjectStorage
{
    public PresignedUrl UploadUrl { get; set; } =
        new("http://storage.local/pictures/upload", DateTime.UtcNow.AddMinutes(15));

    public PresignedUrl DownloadUrl { get; set; } =
        new("http://storage.local/pictures/download", DateTime.UtcNow.AddMinutes(15));

    public Error? UploadUrlError { get; set; }

    public Error? DownloadUrlError { get; set; }

    public StoredObjectMetadata? Metadata { get; set; }

    public Error? MetadataError { get; set; }

    public string ContentSha256 { get; set; } = new('a', ContentChecksum.Length);

    public Error? DeleteError { get; set; }

    public List<DeletedObject> DeletedObjects { get; } = [];

    public string UploadId { get; set; } = "upload-1";

    public string PartUrlPrefix { get; set; } = "http://storage.local/part";

    public Error? StartMultipartError { get; set; }

    public Error? PartUrlError { get; set; }

    public Error? CompleteMultipartError { get; set; }

    public Error? AbortMultipartError { get; set; }

    public int StartMultipartCalls { get; private set; }

    public int CompleteMultipartCalls { get; private set; }

    public List<int> PartUrlRequests { get; } = [];

    public string? LastCompletedUploadId { get; private set; }

    public IReadOnlyCollection<MultipartUploadPartETag>? LastCompletedParts { get; private set; }

    public List<string> AbortedUploads { get; } = [];

    public UploadRequest? LastUploadRequest { get; private set; }

    public int UploadUrlCalls { get; private set; }

    public int DownloadUrlCalls { get; private set; }

    public bool ComputeSha256Called { get; private set; }

    public Task<UnitResult<Error>> EnsureBucketAsync(
        BucketName bucketName,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(UnitResult.Success<Error>());

    public Task<Result<PresignedUrl, Error>> GenerateUploadUrlAsync(
        BucketName bucketName,
        StorageKey key,
        MimeType contentType,
        TimeSpan? lifetime = null,
        CancellationToken cancellationToken = default)
    {
        UploadUrlCalls++;
        LastUploadRequest = new UploadRequest(bucketName, key, contentType, lifetime);

        return Task.FromResult(
            UploadUrlError is null
                ? Result.Success<PresignedUrl, Error>(UploadUrl)
                : Result.Failure<PresignedUrl, Error>(UploadUrlError));
    }

    public Task<Result<PresignedUrl, Error>> GenerateDownloadUrlAsync(
        BucketName bucketName,
        StorageKey key,
        TimeSpan? lifetime = null,
        CancellationToken cancellationToken = default)
    {
        DownloadUrlCalls++;

        return Task.FromResult(
            DownloadUrlError is null
                ? Result.Success<PresignedUrl, Error>(DownloadUrl)
                : Result.Failure<PresignedUrl, Error>(DownloadUrlError));
    }

    public Task<Result<StoredObjectMetadata, Error>> GetObjectMetadataAsync(
        BucketName bucketName,
        StorageKey key,
        CancellationToken cancellationToken = default)
    {
        if (MetadataError is not null)
            return Task.FromResult(Result.Failure<StoredObjectMetadata, Error>(MetadataError));

        if (Metadata is null)
            return Task.FromResult(Result.Failure<StoredObjectMetadata, Error>(FileService.Domain.FileErrors.ObjectNotFound(null)));

        return Task.FromResult(Result.Success<StoredObjectMetadata, Error>(Metadata));
    }

    public Task<Result<string, Error>> ComputeContentSha256Async(
        BucketName bucketName,
        StorageKey key,
        CancellationToken cancellationToken = default)
    {
        ComputeSha256Called = true;

        return Task.FromResult(Result.Success<string, Error>(ContentSha256));
    }

    public Task<Result<MultipartUploadSession, Error>> StartMultipartUploadAsync(
        BucketName bucketName,
        StorageKey key,
        MimeType contentType,
        CancellationToken cancellationToken = default)
    {
        StartMultipartCalls++;

        return Task.FromResult(
            StartMultipartError is null
                ? Result.Success<MultipartUploadSession, Error>(new MultipartUploadSession(UploadId))
                : Result.Failure<MultipartUploadSession, Error>(StartMultipartError));
    }

    public Task<Result<PresignedUrl, Error>> GenerateUploadPartUrlAsync(
        BucketName bucketName,
        StorageKey key,
        string uploadId,
        int partNumber,
        TimeSpan? lifetime = null,
        CancellationToken cancellationToken = default)
    {
        PartUrlRequests.Add(partNumber);

        return Task.FromResult(
            PartUrlError is null
                ? Result.Success<PresignedUrl, Error>(
                    new PresignedUrl($"{PartUrlPrefix}/{partNumber}", DateTime.UtcNow.AddMinutes(60)))
                : Result.Failure<PresignedUrl, Error>(PartUrlError));
    }

    public Task<UnitResult<Error>> CompleteMultipartUploadAsync(
        BucketName bucketName,
        StorageKey key,
        string uploadId,
        IReadOnlyCollection<MultipartUploadPartETag> parts,
        CancellationToken cancellationToken = default)
    {
        CompleteMultipartCalls++;
        LastCompletedUploadId = uploadId;
        LastCompletedParts = parts;

        return Task.FromResult(
            CompleteMultipartError is null
                ? UnitResult.Success<Error>()
                : UnitResult.Failure(CompleteMultipartError));
    }

    public Task<UnitResult<Error>> AbortMultipartUploadAsync(
        BucketName bucketName,
        StorageKey key,
        string uploadId,
        CancellationToken cancellationToken = default)
    {
        AbortedUploads.Add(uploadId);

        return Task.FromResult(
            AbortMultipartError is null
                ? UnitResult.Success<Error>()
                : UnitResult.Failure(AbortMultipartError));
    }

    public Task<UnitResult<Error>> DeleteObjectAsync(
        BucketName bucketName,
        StorageKey key,
        CancellationToken cancellationToken = default)
    {
        if (DeleteError is not null)
            return Task.FromResult(UnitResult.Failure(DeleteError));

        DeletedObjects.Add(new DeletedObject(bucketName, key));

        return Task.FromResult(UnitResult.Success<Error>());
    }

    internal sealed record DeletedObject(BucketName Bucket, StorageKey Key);

    internal sealed record UploadRequest(
        BucketName Bucket,
        StorageKey Key,
        MimeType ContentType,
        TimeSpan? Lifetime);
}
