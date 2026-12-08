using FileService.Core.MediaAssets.Multipart;
using FileService.Core.Options;
using FileService.Core.Storage;
using FileService.Domain.MediaAssets;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace FileService.UnitTests.MediaAssets;

public sealed class MultipartStartHandlerTests
{
    private const long MiB = 1024L * 1024L;

    private readonly FakeMediaAssetsRepository _repository = new();
    private readonly FakeObjectStorage _storage = new();

    [Fact]
    public async Task ExecuteAsync_CreatesPendingAssetAndReturnsPartUrls()
    {
        var handler = CreateHandler();

        var command = new MultipartStartCommand(
            MediaPurpose.Attachment,
            "large.txt",
            "text/plain",
            11 * MiB,
            Guid.CreateVersion7(),
            null,
            null,
            true);

        var result = await handler.ExecuteAsync(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.First().Message : null);

        MultipartStartResponse response = result.Value;

        Assert.Equal("upload-1", response.UploadId);
        Assert.Equal(5 * MiB, response.ChunkSizeBytes);
        Assert.Equal(3, response.Parts.Count);
        Assert.Equal([1, 2, 3], response.Parts.Select(part => part.PartNumber).Order());
        Assert.All(response.Parts, part => Assert.False(string.IsNullOrWhiteSpace(part.UploadUrl)));

        MediaAsset asset = _repository.Asset!;
        Assert.Equal(MediaStatus.PendingUpload, asset.Status);
        Assert.Equal("upload-1", asset.UploadId);
        Assert.Equal(5 * MiB, asset.UploadChunkSize);
        Assert.Equal(3, asset.UploadPartCount);
        Assert.Equal(asset.Id.Value, response.MediaAssetId);
        Assert.Equal(1, _repository.SaveCount);
        Assert.Equal(1, _storage.StartMultipartCalls);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsContentTypeOutsidePolicy()
    {
        var handler = CreateHandler();

        var command = new MultipartStartCommand(
            MediaPurpose.Attachment,
            "large.exe",
            "application/x-msdownload",
            11 * MiB,
            Guid.CreateVersion7(),
            null,
            null,
            true);

        var result = await handler.ExecuteAsync(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.policy.content_type_not_allowed", result.Error.First().Code);
        Assert.Equal(0, _storage.StartMultipartCalls);
        Assert.Equal(0, _repository.SaveCount);
    }

    [Fact]
    public async Task ExecuteAsync_AbortsStorageWhenPartUrlFails()
    {
        _storage.PartUrlError = FileService.Domain.FileErrors.NetworkIssue("storage is down");

        var handler = CreateHandler();

        var command = new MultipartStartCommand(
            MediaPurpose.Attachment,
            "large.txt",
            "text/plain",
            11 * MiB,
            Guid.CreateVersion7(),
            null,
            null,
            true);

        var result = await handler.ExecuteAsync(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("storage.network_issue", result.Error.First().Code);
        Assert.Contains("upload-1", _storage.AbortedUploads);
        Assert.Equal(0, _repository.SaveCount);
    }

    private MultipartStartHandler CreateHandler() =>
        new(
            _repository,
            Options.Create(new MediaOptions()),
            HandlerTestContext.CreateLocationFactory(),
            _storage,
            NullLogger<MultipartStartHandler>.Instance);
}
