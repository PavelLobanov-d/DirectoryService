using FileService.Core.MediaAssets.Multipart;
using FileService.Core.Storage;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static FileService.UnitTests.MediaAssetsTestData;

namespace FileService.UnitTests.MediaAssets;

public sealed class MultipartCompleteHandlerTests
{
    private const long MiB = 1024L * 1024L;
    private const string UploadId = "upload-1";
    private const string ETag = "\"multipart-etag\"";

    private readonly FakeMediaAssetsRepository _repository = new();
    private readonly FakeObjectStorage _storage = new();

    [Fact]
    public async Task ExecuteAsync_CompletesUploadAndMarksAssetReady()
    {
        MediaAsset asset = GivenMultipartAsset(3);
        _storage.Metadata = MetadataFor(asset);

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new MultipartCompleteCommand(asset.Id.Value, UploadId, Parts(3)),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.First().Message : null);
        Assert.Equal(asset.Id.Value, result.Value.MediaAssetId);
        Assert.Equal(MediaStatus.Ready, asset.Status);
        Assert.NotNull(asset.Storage);
        Assert.Equal(1, _repository.SaveCount);
        Assert.Equal(1, _storage.CompleteMultipartCalls);
        Assert.Equal(UploadId, _storage.LastCompletedUploadId);
        Assert.Equal(3, _storage.LastCompletedParts!.Count);
    }

    [Fact]
    public async Task ExecuteAsync_AcceptsPartsInAnyOrder()
    {
        MediaAsset asset = GivenMultipartAsset(3);
        _storage.Metadata = MetadataFor(asset);

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new MultipartCompleteCommand(asset.Id.Value, UploadId, Enumerable.Reverse(Parts(3)).ToList()),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(MediaStatus.Ready, asset.Status);
    }

    [Fact]
    public async Task ExecuteAsync_UsesMetadataChecksumWithoutDownloadingObject()
    {
        MediaAsset asset = GivenMultipartAsset(3);
        byte[] checksum = new byte[32];
        checksum[0] = 0xAB;

        _storage.Metadata = new StoredObjectMetadata(
            StorageKeyFactory.Create(asset).Value,
            asset.Size.Value,
            asset.ContentType,
            ETag,
            Now,
            Convert.ToBase64String(checksum));

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new MultipartCompleteCommand(asset.Id.Value, UploadId, Parts(3)),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(_storage.ComputeSha256Called);
        Assert.Equal(
            Convert.ToHexString(checksum).ToLowerInvariant(),
            asset.Storage!.Checksum.Value);
    }

    [Fact]
    public async Task ExecuteAsync_RecoversWhenStorageUploadWasAlreadyCompleted()
    {
        MediaAsset asset = GivenMultipartAsset(3);
        asset.BeginUpload(Now);
        _storage.Metadata = MetadataFor(asset);
        _storage.CompleteMultipartError = FileService.Domain.FileErrors.MultipartUploadNotFound();

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new MultipartCompleteCommand(asset.Id.Value, UploadId, Parts(3)),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.First().Message : null);
        Assert.Equal(MediaStatus.Ready, asset.Status);
        Assert.NotNull(asset.Storage);
        Assert.Equal(1, _repository.SaveCount);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsRetryableErrorWhenDatabaseSaveFails()
    {
        MediaAsset asset = GivenMultipartAsset(3);
        _storage.Metadata = MetadataFor(asset);
        _repository.SaveError = FileService.Domain.FileErrors.Unknown("database is down");

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new MultipartCompleteCommand(asset.Id.Value, UploadId, Parts(3)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.completion.persistence_pending", result.Error.First().Code);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsIncompletePartSet()
    {
        MediaAsset asset = GivenMultipartAsset(3);

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new MultipartCompleteCommand(asset.Id.Value, UploadId, Parts(2)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.multipart.parts_invalid", result.Error.First().Code);
        Assert.Equal(0, _storage.CompleteMultipartCalls);
        Assert.Equal(MediaStatus.PendingUpload, asset.Status);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsDuplicatePartNumbers()
    {
        MediaAsset asset = GivenMultipartAsset(3);

        var handler = CreateHandler();

        var parts = new List<MultipartUploadPartETag>
        {
            new(1, "\"a\""),
            new(1, "\"b\""),
            new(3, "\"c\""),
        };

        var result = await handler.ExecuteAsync(
            new MultipartCompleteCommand(asset.Id.Value, UploadId, parts),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.multipart.parts_invalid", result.Error.First().Code);
        Assert.Equal(0, _storage.CompleteMultipartCalls);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsUploadIdMismatch()
    {
        MediaAsset asset = GivenMultipartAsset(3);

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new MultipartCompleteCommand(asset.Id.Value, "other-upload", Parts(3)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.multipart.upload_id_mismatch", result.Error.First().Code);
        Assert.Equal(0, _storage.CompleteMultipartCalls);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsRepeatedComplete()
    {
        MediaAsset asset = GivenMultipartAsset(3);
        asset.BeginUpload(Now);
        asset.MarkReady(CreateStorage(asset), Now);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new MultipartCompleteCommand(asset.Id.Value, UploadId, Parts(3)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.completion.already_completed", result.Error.First().Code);
        Assert.Equal(0, _storage.CompleteMultipartCalls);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsStorageError()
    {
        MediaAsset asset = GivenMultipartAsset(3);
        _storage.CompleteMultipartError = FileService.Domain.FileErrors.MultipartUploadNotFound();

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new MultipartCompleteCommand(asset.Id.Value, UploadId, Parts(3)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.multipart.upload_not_found", result.Error.First().Code);
        Assert.Equal(MediaStatus.PendingUpload, asset.Status);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsMetadataMismatchAndCleansObject()
    {
        MediaAsset asset = GivenMultipartAsset(3);
        _storage.Metadata = new StoredObjectMetadata(
            StorageKeyFactory.Create(asset).Value,
            asset.Size.Value + 1,
            asset.ContentType,
            ETag,
            Now,
            null);

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new MultipartCompleteCommand(asset.Id.Value, UploadId, Parts(3)),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.storage.size_mismatch", result.Error.First().Code);
        Assert.Equal(MediaStatus.Failed, asset.Status);
        Assert.Single(_storage.DeletedObjects);
    }

    private MediaAsset GivenMultipartAsset(int partCount)
    {
        MediaAsset asset = CreateAsset(
            purpose: MediaPurpose.Attachment,
            fileName: "large.txt",
            contentType: "text/plain",
            size: 11 * MiB,
            temporary: true);

        asset.AttachMultipartUpload(UploadId, 5 * MiB, partCount, Now);
        _repository.Asset = asset;

        return asset;
    }

    private static StoredObjectMetadata MetadataFor(MediaAsset asset) =>
        new(
            StorageKeyFactory.Create(asset).Value,
            asset.Size.Value,
            asset.ContentType,
            ETag,
            Now,
            null);

    private static List<MultipartUploadPartETag> Parts(int count) =>
        Enumerable.Range(1, count)
            .Select(number => new MultipartUploadPartETag(number, $"\"etag-{number}\""))
            .ToList();

    private MultipartCompleteHandler CreateHandler() =>
        new(
            _repository,
            HandlerTestContext.CreateLocationFactory(),
            _storage,
            HandlerTestContext.CreateCompletionService(_repository, _storage),
            NullLogger<MultipartCompleteHandler>.Instance);
}
