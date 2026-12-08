using FileService.Core.MediaAssets.Upload;
using FileService.Core.Options;
using FileService.Domain;
using FileService.Domain.MediaAssets;
using Microsoft.Extensions.Options;
using Xunit;

namespace FileService.UnitTests.MediaAssets;

public sealed class InitiateUploadHandlerTests
{
    private readonly FakeMediaAssetsRepository _repository = new();
    private readonly FakeObjectStorage _storage = new();

    [Fact]
    public async Task ExecuteAsync_CreatesPendingAssetAndReturnsUploadContract()
    {
        var handler = CreateHandler();

        var command = new InitiateUploadCommand(
            MediaPurpose.UserAvatar,
            "avatar.png",
            "image/png",
            1024,
            Guid.CreateVersion7(),
            null,
            null,
            true);

        var result = await handler.ExecuteAsync(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.First().Message : null);

        InitiateUploadResponse response = result.Value;

        Assert.Equal("PUT", response.Method);
        Assert.Equal("image/png", response.Headers["Content-Type"]);
        Assert.Equal(_storage.UploadUrl.Url, response.UploadUrl);
        Assert.Equal(_storage.UploadUrl.ExpiresAtUtc, response.ExpiresAtUtc);
        Assert.Equal(_repository.AddedAssetId, response.FileId);
        Assert.NotNull(_repository.Asset);
        Assert.Equal(MediaStatus.PendingUpload, _repository.Asset!.Status);
        Assert.Equal(1, _repository.SaveCount);

        Assert.NotNull(_storage.LastUploadRequest);
        Assert.Equal("pictures", _storage.LastUploadRequest!.Bucket.Value);
        Assert.Equal("image/png", _storage.LastUploadRequest.ContentType.Value);
        Assert.DoesNotContain("avatar.png", _storage.LastUploadRequest.Key.Value, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsContentTypeOutsidePolicy()
    {
        var handler = CreateHandler();

        var command = new InitiateUploadCommand(
            MediaPurpose.UserAvatar,
            "avatar.gif",
            "image/gif",
            1024,
            Guid.CreateVersion7(),
            null,
            null,
            true);

        var result = await handler.ExecuteAsync(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.policy.content_type_not_allowed", result.Error.First().Code);
        Assert.Equal(0, _storage.UploadUrlCalls);
        Assert.Null(_repository.AddedAssetId);
    }

    [Fact]
    public async Task ExecuteAsync_RequiresUploader()
    {
        var handler = CreateHandler();

        var command = new InitiateUploadCommand(
            MediaPurpose.UserAvatar,
            "avatar.png",
            "image/png",
            1024,
            null,
            null,
            null,
            true);

        var result = await handler.ExecuteAsync(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.uploader.required", result.Error.First().Code);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsStorageErrorWithoutPersisting()
    {
        _storage.UploadUrlError = FileErrors.NetworkIssue("storage is down");

        var handler = CreateHandler();

        var command = new InitiateUploadCommand(
            MediaPurpose.UserAvatar,
            "avatar.png",
            "image/png",
            1024,
            Guid.CreateVersion7(),
            null,
            null,
            true);

        var result = await handler.ExecuteAsync(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("storage.network_issue", result.Error.First().Code);
        Assert.Null(_repository.AddedAssetId);
        Assert.Equal(0, _repository.SaveCount);
    }

    private InitiateUploadHandler CreateHandler() =>
        new(
            _repository,
            Options.Create(new MediaOptions()),
            HandlerTestContext.CreateLocationFactory(),
            _storage);
}
