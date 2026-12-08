using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;
using Xunit;
using static FileService.UnitTests.MediaAssetsTestData;

namespace FileService.UnitTests.Storage;

public sealed class StorageKeyFactoryTests
{
    [Fact]
    public void Create_ProducesSafeKeyWithAssetId()
    {
        MediaAsset asset = CreateAsset(
            purpose: MediaPurpose.Attachment,
            fileName: "report.pdf",
            contentType: "application/pdf",
            temporary: true);

        var result = StorageKeyFactory.Create(asset);

        Assert.True(result.IsSuccess);
        Assert.StartsWith("media/attachment/", result.Value.Value, StringComparison.Ordinal);
        Assert.Contains(asset.Id.Value.ToString("N"), result.Value.Value, StringComparison.Ordinal);
        Assert.EndsWith(".pdf", result.Value.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("report", result.Value.Value, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("..", result.Value.Value, StringComparison.Ordinal);
        Assert.True(StorageKey.Create(result.Value.Value).IsSuccess);
    }

    [Fact]
    public void Create_DoesNotUseClientFileNameAsPath()
    {
        MediaAsset asset = CreateAsset(
            purpose: MediaPurpose.MarkdownImage,
            fileName: "folder.image.final.png",
            contentType: "image/png",
            temporary: true);

        var result = StorageKeyFactory.Create(asset);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain("folder", result.Value.Value, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("final", result.Value.Value, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(".png", result.Value.Value, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("report.a b")]
    [InlineData("файл.док")]
    [InlineData("file.tar.gz.backup")]
    public void Create_OmitsUnsafeExtension(string fileName)
    {
        MediaAsset asset = CreateAsset(
            purpose: MediaPurpose.Attachment,
            fileName: fileName,
            contentType: "application/pdf",
            temporary: true);

        var result = StorageKeyFactory.Create(asset);

        Assert.True(result.IsSuccess);
        Assert.True(StorageKey.Create(result.Value.Value).IsSuccess);
        Assert.DoesNotContain(" ", result.Value.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("док", result.Value.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_IsDeterministic()
    {
        MediaAsset asset = CreateAsset(
            purpose: MediaPurpose.VideoLesson,
            fileName: "lesson.mp4",
            contentType: "video/mp4",
            temporary: true);

        var first = StorageKeyFactory.Create(asset);
        var second = StorageKeyFactory.Create(asset);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(first.Value.Value, second.Value.Value);
    }

    [Fact]
    public void Create_RejectsEmptyAssetId()
    {
        var result = StorageKeyFactory.Create(
            MediaPurpose.Attachment,
            new MediaAssetId(Guid.Empty),
            FileName.Create("report.pdf").Value,
            Now);

        Assert.True(result.IsFailure);
        Assert.Equal("storage.key.invalid_asset", result.Error.Code);
    }

    [Fact]
    public void Create_RejectsUnknownPurpose()
    {
        var result = StorageKeyFactory.Create(
            (MediaPurpose)999,
            MediaAssetId.New(),
            FileName.Create("report.pdf").Value,
            Now);

        Assert.True(result.IsFailure);
        Assert.Equal("storage.key.invalid_purpose", result.Error.Code);
    }
}
