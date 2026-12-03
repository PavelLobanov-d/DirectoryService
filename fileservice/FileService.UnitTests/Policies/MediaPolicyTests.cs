using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Policies;
using FileService.Domain.MediaAssets.ValueObjects;
using Xunit;

namespace FileService.UnitTests.Policies;

public sealed class MediaPolicyTests
{
    [Fact]
    public void Catalog_DefinesPolicyForEveryPurpose()
    {
        MediaPurpose[] purposes = Enum.GetValues<MediaPurpose>();

        Assert.Equal(purposes.Length, MediaPolicyCatalog.GetAll().Count);

        foreach (MediaPurpose purpose in purposes)
        {
            Assert.True(MediaPolicyCatalog.Get(purpose).IsSuccess);
        }
    }

    [Theory]
    [InlineData("image/png")]
    [InlineData("image/jpeg")]
    [InlineData("image/webp")]
    public void UserAvatar_AllowsImageTypes(string contentType)
    {
        MediaPolicy policy = MediaPolicyCatalog.Get(MediaPurpose.UserAvatar).Value;

        var result = policy.Validate(
            MediaSize.Create(1024).Value,
            MimeType.Create(contentType).Value);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void UserAvatar_RejectsDocumentType()
    {
        MediaPolicy policy = MediaPolicyCatalog.Get(MediaPurpose.UserAvatar).Value;

        var result = policy.Validate(
            MediaSize.Create(1024).Value,
            MimeType.Create("application/pdf").Value);

        Assert.True(result.IsFailure);
        Assert.Equal("media.policy.content_type_not_allowed", result.Error.Code);
    }

    [Fact]
    public void UserAvatar_RejectsSizeAboveLimit()
    {
        MediaPolicy policy = MediaPolicyCatalog.Get(MediaPurpose.UserAvatar).Value;

        var result = policy.Validate(
            MediaSize.Create(policy.MaxSizeBytes + 1).Value,
            MimeType.Create("image/png").Value);

        Assert.True(result.IsFailure);
        Assert.Equal("media.policy.size_exceeded", result.Error.Code);
    }

    [Fact]
    public void VideoLesson_AllowsOnlyVideoTypes()
    {
        MediaPolicy policy = MediaPolicyCatalog.Get(MediaPurpose.VideoLesson).Value;

        Assert.True(policy.Validate(MediaSize.Create(1024).Value, MimeType.Create("video/mp4").Value).IsSuccess);
        Assert.True(policy.Validate(MediaSize.Create(1024).Value, MimeType.Create("image/png").Value).IsFailure);
    }

    [Fact]
    public void Attachment_AllowsPdf()
    {
        MediaPolicy policy = MediaPolicyCatalog.Get(MediaPurpose.Attachment).Value;

        var result = policy.Validate(
            MediaSize.Create(1024).Value,
            MimeType.Create("application/pdf").Value);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Catalog_RejectsUnknownPurpose()
    {
        var result = MediaPolicyCatalog.Get((MediaPurpose)999);

        Assert.True(result.IsFailure);
        Assert.Equal("media.policy.unknown", result.Error.Code);
    }
}
