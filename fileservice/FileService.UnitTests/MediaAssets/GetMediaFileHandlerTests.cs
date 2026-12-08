using FileService.Core.MediaAssets.Get;
using FileService.Core.Storage;
using FileService.Domain;
using FileService.Domain.MediaAssets;
using Microsoft.Extensions.Options;
using Xunit;
using static FileService.UnitTests.MediaAssetsTestData;

namespace FileService.UnitTests.MediaAssets;

public sealed class GetMediaFileHandlerTests
{
    private readonly FakeMediaAssetsRepository _repository = new();
    private readonly FakeObjectStorage _storage = new();

    [Fact]
    public async Task ExecuteAsync_ReturnsFreshDownloadUrlForReadyAsset()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.BeginUpload(Now);
        asset.MarkReady(CreateStorage(asset), Now);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new GetMediaFileQuery(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.First().Message : null);

        MediaFileResponse response = result.Value;

        Assert.Equal(asset.Id.Value, response.FileId);
        Assert.Equal("GET", response.Method);
        Assert.Equal(_storage.DownloadUrl.Url, response.DownloadUrl);
        Assert.Equal(_storage.DownloadUrl.ExpiresAtUtc, response.ExpiresAtUtc);
        Assert.Equal(asset.Storage!.ContentType.Value, response.ContentType);
        Assert.Equal(asset.Storage.Size.Value, response.SizeBytes);
        Assert.Equal("UserAvatar", response.Purpose);
        Assert.Equal(asset.TargetEntityType, response.TargetEntityType);
        Assert.Equal(asset.TargetEntityId, response.TargetEntityId);
        Assert.Equal(1, _storage.DownloadUrlCalls);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsMetadataWithoutUrlForPendingAsset()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new GetMediaFileQuery(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        MediaFileResponse response = result.Value;

        Assert.Equal("PendingUpload", response.Status);
        Assert.Equal("UserAvatar", response.Purpose);
        Assert.Null(response.DownloadUrl);
        Assert.Null(response.Method);
        Assert.Null(response.ExpiresAtUtc);
        Assert.Equal(0, _storage.DownloadUrlCalls);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsNotFoundForDeletedAsset()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.Delete(Now);
        _repository.Asset = asset;

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new GetMediaFileQuery(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.not_found", result.Error.First().Code);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsNotFoundForUnknownAsset()
    {
        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new GetMediaFileQuery(Guid.CreateVersion7()),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.not_found", result.Error.First().Code);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsEmptyFileId()
    {
        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new GetMediaFileQuery(Guid.Empty),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("storage.key.invalid_asset", result.Error.First().Code);
    }

    [Fact]
    public async Task ExecuteAsync_PropagatesStorageError()
    {
        MediaAsset asset = CreateAsset(temporary: true);
        asset.BeginUpload(Now);
        asset.MarkReady(CreateStorage(asset), Now);
        _repository.Asset = asset;
        _storage.DownloadUrlError = FileErrors.AccessDenied("denied");

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new GetMediaFileQuery(asset.Id.Value),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("storage.access_denied", result.Error.First().Code);
    }

    private GetMediaFileHandler CreateHandler()
    {
        var options = new ObjectStorageOptions
        {
            PicturesBucket = "pictures",
            VideosBucket = "videos",
            DocumentsBucket = "documents",
        };

        return new GetMediaFileHandler(
            _repository,
            new StorageBucketResolver(Options.Create(options)),
            _storage);
    }
}
