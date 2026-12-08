using FileService.Core.MediaAssets.Upload;
using FileService.Core.Storage;
using FileService.Domain;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;
using Xunit;
using static FileService.UnitTests.MediaAssetsTestData;

namespace FileService.UnitTests.MediaAssets;

public sealed class CompleteUploadHandlerTests
{
    private const string ETag = "\"etag-1\"";

    private readonly FakeMediaAssetsRepository _repository = new();
    private readonly FakeObjectStorage _storage = new();

    [Fact]
    public async Task ExecuteAsync_MarksAssetReadyWithActualMetadata()
    {
        MediaAsset asset = GivenAsset();
        StorageKey key = StorageKeyFactory.Create(asset).Value;
        _storage.Metadata = new StoredObjectMetadata(
            key,
            asset.Size.Value,
            asset.ContentType,
            ETag,
            Now,
            null);

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CompleteUploadCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.First().Message : null);

        CompleteUploadResponse response = result.Value;

        Assert.Equal("Ready", response.Status);
        Assert.Equal(asset.Size.Value, response.SizeBytes);
        Assert.Equal(asset.ContentType.Value, response.ContentType);
        Assert.Equal(key.Value, response.StorageKey);
        Assert.Equal(ETag, response.ETag);
        Assert.Equal(new string('a', ContentChecksum.Length), response.ChecksumSha256);
        Assert.True(_storage.ComputeSha256Called);

        Assert.Equal(MediaStatus.Ready, asset.Status);
        Assert.NotNull(asset.Storage);
        Assert.Equal(key, asset.Storage!.StorageKey);
        Assert.Equal(1, _repository.SaveCount);
    }

    [Fact]
    public async Task ExecuteAsync_UsesChecksumFromMetadataWhenPresent()
    {
        MediaAsset asset = GivenAsset();
        StorageKey key = StorageKeyFactory.Create(asset).Value;
        byte[] rawChecksum = new byte[32];
        rawChecksum[0] = 0xAB;

        _storage.Metadata = new StoredObjectMetadata(
            key,
            asset.Size.Value,
            asset.ContentType,
            ETag,
            Now,
            Convert.ToBase64String(rawChecksum));

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CompleteUploadCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        string expected = Convert.ToHexString(rawChecksum).ToLowerInvariant();

        Assert.Equal(expected, result.Value.ChecksumSha256);
        Assert.False(_storage.ComputeSha256Called);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsUploadNotFoundWhenObjectMissing()
    {
        MediaAsset asset = GivenAsset();
        _storage.MetadataError = FileErrors.ObjectNotFound("missing");

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CompleteUploadCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.completion.upload_not_found", result.Error.First().Code);
        Assert.Equal(0, _repository.SaveCount);
        Assert.Equal(MediaStatus.PendingUpload, asset.Status);
        Assert.Null(asset.Storage);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsSizeMismatch()
    {
        MediaAsset asset = GivenAsset();
        StorageKey key = StorageKeyFactory.Create(asset).Value;
        _storage.Metadata = new StoredObjectMetadata(
            key,
            asset.Size.Value + 1,
            asset.ContentType,
            ETag,
            Now,
            null);

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CompleteUploadCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.storage.size_mismatch", result.Error.First().Code);
        Assert.Equal(0, _repository.SaveCount);
        Assert.Null(asset.Storage);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsContentTypeMismatch()
    {
        MediaAsset asset = GivenAsset();
        StorageKey key = StorageKeyFactory.Create(asset).Value;
        _storage.Metadata = new StoredObjectMetadata(
            key,
            asset.Size.Value,
            MimeType.Create("image/webp").Value,
            ETag,
            Now,
            null);

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CompleteUploadCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.storage.content_type_mismatch", result.Error.First().Code);
        Assert.Equal(0, _repository.SaveCount);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsRepeatedCompletion()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.BeginUpload(Now);
        asset.MarkReady(CreateStorage(asset), Now);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CompleteUploadCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.completion.already_completed", result.Error.First().Code);
        Assert.Equal(0, _repository.SaveCount);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsDeletedAsset()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.Delete(Now);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CompleteUploadCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.not_found", result.Error.First().Code);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsNotFoundForUnknownAsset()
    {
        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CompleteUploadCommand(Guid.CreateVersion7()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.not_found", result.Error.First().Code);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsMultipartAssetForSingleCompletion()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.AttachMultipartUpload("upload-1", 5 * 1024 * 1024, 3, Now);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CompleteUploadCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.completion.multipart_required", result.Error.First().Code);
        Assert.Equal(0, _repository.SaveCount);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsEmptyFileId()
    {
        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CompleteUploadCommand(Guid.Empty),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("storage.key.invalid_asset", result.Error.First().Code);
    }

    private MediaAsset GivenAsset()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        _repository.Asset = asset;

        return asset;
    }

    private CompleteUploadHandler CreateHandler() =>
        new(
            _repository,
            HandlerTestContext.CreateLocationFactory(),
            HandlerTestContext.CreateCompletionService(_repository, _storage));
}
