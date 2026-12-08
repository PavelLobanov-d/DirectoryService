using FileService.Core.Storage;
using FileService.Domain.MediaAssets;
using Microsoft.Extensions.Options;
using Xunit;
using static FileService.UnitTests.MediaAssetsTestData;

namespace FileService.UnitTests.Storage;

public sealed class MediaStorageLocationFactoryTests
{
    [Fact]
    public void Create_ReturnsBucketAndSafeKey()
    {
        var options = new ObjectStorageOptions
        {
            PicturesBucket = "pictures",
            VideosBucket = "videos",
            DocumentsBucket = "documents",
        };

        var resolver = new StorageBucketResolver(Options.Create(options));
        var factory = new MediaStorageLocationFactory(resolver);
        MediaAsset asset = CreateAsset(
            purpose: MediaPurpose.Attachment,
            fileName: "report.pdf",
            contentType: "application/pdf",
            temporary: true);

        var result = factory.Create(asset);

        Assert.True(result.IsSuccess);
        Assert.Equal("documents", result.Value.Bucket.Value);
        Assert.StartsWith("media/attachment/", result.Value.Key.Value, StringComparison.Ordinal);
        Assert.EndsWith(".pdf", result.Value.Key.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_ReturnsErrorWhenBucketIsMisconfigured()
    {
        var options = new ObjectStorageOptions
        {
            PicturesBucket = "pictures",
            VideosBucket = "videos",
            DocumentsBucket = "Bad_Name",
        };

        var resolver = new StorageBucketResolver(Options.Create(options));
        var factory = new MediaStorageLocationFactory(resolver);
        MediaAsset asset = CreateAsset(
            purpose: MediaPurpose.Attachment,
            fileName: "report.pdf",
            contentType: "application/pdf",
            temporary: true);

        var result = factory.Create(asset);

        Assert.True(result.IsFailure);
        Assert.Equal("storage.bucket.invalid", result.Error.Code);
    }
}
