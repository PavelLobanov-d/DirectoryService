using FileService.Core.MediaAssets.Multipart;
using FileService.Domain.MediaAssets;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static FileService.UnitTests.MediaAssetsTestData;

namespace FileService.UnitTests.MediaAssets;

public sealed class MultipartAbortHandlerTests
{
    private const long MiB = 1024L * 1024L;
    private const string UploadId = "upload-1";

    private readonly FakeMediaAssetsRepository _repository = new();
    private readonly FakeObjectStorage _storage = new();

    [Fact]
    public async Task ExecuteAsync_AbortsUploadAndDeletesAsset()
    {
        MediaAsset asset = GivenMultipartAsset();
        asset.BeginUpload(Now);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new MultipartAbortCommand(asset.Id.Value, UploadId),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.First().Message : null);
        Assert.Equal("Deleted", result.Value.Status);
        Assert.Equal(MediaStatus.Deleted, asset.Status);
        Assert.Contains(UploadId, _storage.AbortedUploads);
        Assert.Single(_storage.DeletedObjects);
        Assert.Equal(1, _repository.SaveCount);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsUploadIdMismatch()
    {
        MediaAsset asset = GivenMultipartAsset();
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new MultipartAbortCommand(asset.Id.Value, "other-upload"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.multipart.upload_id_mismatch", result.Error.First().Code);
        Assert.Empty(_storage.AbortedUploads);
        Assert.Equal(MediaStatus.PendingUpload, asset.Status);
    }

    [Fact]
    public async Task ExecuteAsync_IsIdempotentForDeletedAsset()
    {
        MediaAsset asset = GivenMultipartAsset();
        asset.Delete(Now);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new MultipartAbortCommand(asset.Id.Value, UploadId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Deleted", result.Value.Status);
        Assert.Empty(_storage.AbortedUploads);
        Assert.Equal(0, _repository.SaveCount);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsNotFoundForUnknownAsset()
    {
        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new MultipartAbortCommand(Guid.CreateVersion7(), UploadId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.not_found", result.Error.First().Code);
    }

    [Fact]
    public async Task ExecuteAsync_DeletesAssetWhenStorageAbortFails()
    {
        MediaAsset asset = GivenMultipartAsset();
        _repository.Asset = asset;
        _storage.AbortMultipartError = FileService.Domain.FileErrors.NetworkIssue("storage is down");

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new MultipartAbortCommand(asset.Id.Value, UploadId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(MediaStatus.Deleted, asset.Status);
        Assert.Equal(1, _repository.SaveCount);
    }

    private static MediaAsset GivenMultipartAsset()
    {
        MediaAsset asset = CreateAsset(
            purpose: MediaPurpose.Attachment,
            fileName: "large.txt",
            contentType: "text/plain",
            size: 11 * MiB,
            temporary: true);

        asset.AttachMultipartUpload(UploadId, 5 * MiB, 3, Now);

        return asset;
    }

    private MultipartAbortHandler CreateHandler() =>
        new(
            _repository,
            HandlerTestContext.CreateLocationFactory(),
            _storage,
            NullLogger<MultipartAbortHandler>.Instance);
}
