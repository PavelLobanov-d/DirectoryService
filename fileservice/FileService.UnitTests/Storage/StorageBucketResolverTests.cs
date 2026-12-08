using FileService.Core.Storage;
using FileService.Domain.MediaAssets;
using Microsoft.Extensions.Options;
using Xunit;

namespace FileService.UnitTests.Storage;

public sealed class StorageBucketResolverTests
{
    private static StorageBucketResolver CreateResolver(
        string pictures = "pictures",
        string videos = "videos",
        string documents = "documents")
    {
        var options = new ObjectStorageOptions
        {
            PicturesBucket = pictures,
            VideosBucket = videos,
            DocumentsBucket = documents,
        };

        return new StorageBucketResolver(Options.Create(options));
    }

    [Theory]
    [InlineData(MediaPurpose.UserAvatar, "pictures")]
    [InlineData(MediaPurpose.CourseCover, "pictures")]
    [InlineData(MediaPurpose.MarkdownImage, "pictures")]
    [InlineData(MediaPurpose.OfficePhoto, "pictures")]
    [InlineData(MediaPurpose.VideoLesson, "videos")]
    [InlineData(MediaPurpose.Attachment, "documents")]
    public void Resolve_MapsPurposeToBucket(MediaPurpose purpose, string expectedBucket)
    {
        StorageBucketResolver resolver = CreateResolver();

        var result = resolver.Resolve(purpose);

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedBucket, result.Value.Value);
    }

    [Fact]
    public void Resolve_RejectsUnknownPurpose()
    {
        StorageBucketResolver resolver = CreateResolver();

        var result = resolver.Resolve((MediaPurpose)999);

        Assert.True(result.IsFailure);
        Assert.Equal("storage.bucket.unknown_purpose", result.Error.Code);
    }

    [Fact]
    public void ResolveAll_ReturnsDistinctConfiguredBuckets()
    {
        StorageBucketResolver resolver = CreateResolver(
            pictures: "pictures",
            videos: "pictures",
            documents: "documents");

        var result = resolver.ResolveAll();

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
    }

    [Fact]
    public void ResolveAll_RejectsInvalidBucketName()
    {
        StorageBucketResolver resolver = CreateResolver(pictures: "Bad_Name");

        var result = resolver.ResolveAll();

        Assert.True(result.IsFailure);
        Assert.Equal("storage.bucket.invalid", result.Error.Code);
    }

    [Fact]
    public void ResolveAll_RejectsEmptyBucketName()
    {
        StorageBucketResolver resolver = CreateResolver(videos: "   ");

        var result = resolver.ResolveAll();

        Assert.True(result.IsFailure);
        Assert.Equal("storage.bucket.required", result.Error.Code);
    }
}
