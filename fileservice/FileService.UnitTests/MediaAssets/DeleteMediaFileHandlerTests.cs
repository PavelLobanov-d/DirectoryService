using FileService.Core.MediaAssets.Lifecycle;
using FileService.Domain;
using FileService.Domain.MediaAssets;
using Xunit;
using static FileService.UnitTests.MediaAssetsTestData;

namespace FileService.UnitTests.MediaAssets;

public sealed class DeleteMediaFileHandlerTests
{
    private readonly FakeMediaAssetsRepository _repository = new();
    private readonly FakeObjectStorage _storage = new();

    [Fact]
    public async Task ExecuteAsync_DeletesReadyAssetAndCleansStorage()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.BeginUpload(Now);
        asset.MarkReady(CreateStorage(asset), Now);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new DeleteMediaFileCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.First().Message : null);
        Assert.Equal("Deleted", result.Value.Status);
        Assert.Equal(MediaStatus.Deleted, asset.Status);
        Assert.NotNull(asset.DeletedAt);
        Assert.Equal(1, _repository.SaveCount);
        Assert.Single(_storage.DeletedObjects);
    }

    [Fact]
    public async Task ExecuteAsync_IsIdempotentForDeletedAsset()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.BeginUpload(Now);
        asset.MarkReady(CreateStorage(asset), Now);
        asset.Delete(Now);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new DeleteMediaFileCommand(asset.Id.Value),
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
            new DeleteMediaFileCommand(Guid.CreateVersion7()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.not_found", result.Error.First().Code);
    }

    [Fact]
    public async Task ExecuteAsync_SucceedsWhenObjectIsAlreadyMissing()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.BeginUpload(Now);
        asset.MarkReady(CreateStorage(asset), Now);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new DeleteMediaFileCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(MediaStatus.Deleted, asset.Status);
    }

    [Fact]
    public async Task ExecuteAsync_SucceedsWhenStorageCleanupFails()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.BeginUpload(Now);
        asset.MarkReady(CreateStorage(asset), Now);
        _repository.Asset = asset;
        _storage.DeleteError = FileErrors.NetworkIssue("storage is down");

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new DeleteMediaFileCommand(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(MediaStatus.Deleted, asset.Status);
        Assert.Equal(1, _repository.SaveCount);
    }

    private DeleteMediaFileHandler CreateHandler() =>
        new(_repository, HandlerTestContext.CreateCleanupService(_storage));
}
