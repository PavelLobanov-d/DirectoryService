using FileService.Core.MediaAssets.Get;
using FileService.Core.Storage;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using static FileService.UnitTests.MediaAssetsTestData;

namespace FileService.UnitTests.MediaAssets;

public sealed class ListMediaFilesHandlerTests
{
    private const string TargetType = "course";

    private readonly FakeMediaAssetsRepository _repository = new();
    private readonly FakeObjectStorage _storage = new();

    [Fact]
    public async Task ExecuteAsync_ReturnsReadyFilesForTarget()
    {
        Guid targetId = Guid.CreateVersion7();

        MediaAsset first = GivenReadyAsset(targetId, "first.txt");
        MediaAsset second = GivenReadyAsset(targetId, "second.txt");

        GivenReadyAsset(Guid.CreateVersion7(), "foreign.txt");

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new ListMediaFilesQuery(TargetType, targetId),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.First().Message : null);
        Assert.Equal(2, result.Value.Count);
        Assert.Contains(result.Value, item => item.FileId == first.Id.Value);
        Assert.Contains(result.Value, item => item.FileId == second.Id.Value);
        Assert.All(result.Value, item => Assert.Equal(_storage.DownloadUrl.Url, item.DownloadUrl));
        Assert.All(result.Value, item => Assert.Equal("GET", item.Method));
        Assert.Equal(2, _storage.DownloadUrlCalls);
    }

    [Fact]
    public async Task ExecuteAsync_ExcludesPendingAndDeletedAssets()
    {
        Guid targetId = Guid.CreateVersion7();
        EntityReference target = TargetOf(targetId);

        MediaAsset pending = CreateAsset(
            purpose: MediaPurpose.Attachment,
            fileName: "pending.txt",
            contentType: "text/plain",
            temporary: false,
            target: target);
        _repository.TargetAssets.Add(pending);

        MediaAsset deleted = GivenReadyAsset(targetId, "deleted.txt");
        deleted.Delete(Now);

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new ListMediaFilesQuery(TargetType, targetId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
        Assert.Equal(0, _storage.DownloadUrlCalls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("course")]
    public async Task ExecuteAsync_RejectsIncompleteTarget(string? type)
    {
        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new ListMediaFilesQuery(type, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.target.invalid", result.Error.First().Code);
    }

    [Fact]
    public async Task ExecuteAsync_RejectsEmptyTargetId()
    {
        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new ListMediaFilesQuery(TargetType, Guid.Empty),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.target.invalid", result.Error.First().Code);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsItemsWithoutUrlWhenOneUrlFails()
    {
        Guid targetId = Guid.CreateVersion7();
        GivenReadyAsset(targetId, "file.txt");
        _storage.DownloadUrlError = FileService.Domain.FileErrors.NetworkIssue("storage is down");

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new ListMediaFilesQuery(TargetType, targetId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Null(result.Value[0].DownloadUrl);
    }

    [Fact]
    public async Task ExecuteAsync_AppliesPagination()
    {
        Guid targetId = Guid.CreateVersion7();

        GivenReadyAsset(targetId, "first.txt");
        GivenReadyAsset(targetId, "second.txt");
        GivenReadyAsset(targetId, "third.txt");

        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new ListMediaFilesQuery(TargetType, targetId, Page: 2, PageSize: 1),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task ExecuteAsync_RejectsInvalidPagination(int page, int pageSize)
    {
        var handler = CreateHandler();

        var result = await handler.ExecuteAsync(
            new ListMediaFilesQuery(TargetType, Guid.CreateVersion7(), page, pageSize),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("media.list.pagination_invalid", result.Error.First().Code);
    }

    private MediaAsset GivenReadyAsset(Guid targetId, string fileName)
    {
        MediaAsset asset = CreateAsset(
            purpose: MediaPurpose.Attachment,
            fileName: fileName,
            contentType: "text/plain",
            temporary: false,
            target: TargetOf(targetId));

        asset.BeginUpload(Now);
        asset.MarkReady(CreateStorage(asset, storageKey: $"media/attachment/2026/{asset.Id.Value:N}.txt"), Now);
        _repository.TargetAssets.Add(asset);

        return asset;
    }

    private static EntityReference TargetOf(Guid id) =>
        EntityReference.Create(ExternalEntityType.Create(TargetType).Value, id).Value;

    private ListMediaFilesHandler CreateHandler()
    {
        var options = new ObjectStorageOptions
        {
            PicturesBucket = "pictures",
            VideosBucket = "videos",
            DocumentsBucket = "documents",
        };

        return new ListMediaFilesHandler(
            _repository,
            new StorageBucketResolver(Options.Create(options)),
            _storage,
            NullLogger<ListMediaFilesHandler>.Instance);
    }
}
