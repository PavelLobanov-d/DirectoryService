using FileService.Core.MediaAssets.Lifecycle;
using FileService.Domain.MediaAssets;
using Xunit;
using static FileService.UnitTests.MediaAssetsTestData;

namespace FileService.UnitTests.MediaAssets;

public sealed class CancelUploadHandlerTests
{
    private readonly FakeMediaAssetsRepository _repository = new();
    private readonly FakeObjectStorage _storage = new();

    [Fact]
    public async Task ExecuteAsync_CancelsPendingUploadAndCleansStorage()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CancelUploadCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.First().Message : null);
        Assert.Equal("Deleted", result.Value.Status);
        Assert.Equal(MediaStatus.Deleted, asset.Status);
        Assert.NotNull(asset.DeletedAt);
        Assert.Equal(1, _repository.SaveCount);
        Assert.Single(_storage.DeletedObjects);
        Assert.Equal(asset.Id.Value, result.Value.FileId);
    }

    [Fact]
    public async Task ExecuteAsync_CancelsUploadingAssetAfterPartialUpload()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.BeginUpload(Now);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CancelUploadCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(MediaStatus.Deleted, asset.Status);
        Assert.Single(_storage.DeletedObjects);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsReadyAsset()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.BeginUpload(Now);
        asset.MarkReady(CreateStorage(asset), Now);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CancelUploadCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.cancel.status_conflict", result.Error.First().Code);
        Assert.Equal(MediaStatus.Ready, asset.Status);
        Assert.Empty(_storage.DeletedObjects);
        Assert.Equal(0, _repository.SaveCount);
    }

    [Fact]
    public async Task ExecuteAsync_IsIdempotentForDeletedAsset()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.Delete(Now);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CancelUploadCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Deleted", result.Value.Status);
        Assert.Equal(0, _repository.SaveCount);
        Assert.Single(_storage.DeletedObjects);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsNotFoundForUnknownAsset()
    {
        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CancelUploadCommand(Guid.CreateVersion7()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.not_found", result.Error.First().Code);
    }

    [Fact]
    public async Task ExecuteAsync_SucceedsWhenStorageCleanupFails()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        _repository.Asset = asset;
        _storage.DeleteError = FileService.Domain.FileErrors.NetworkIssue("storage is down");

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new CancelUploadCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(MediaStatus.Deleted, asset.Status);
        Assert.Equal(1, _repository.SaveCount);
    }

    private CancelUploadHandler CreateHandler() =>
        new(_repository, HandlerTestContext.CreateCleanupService(_storage));
}
