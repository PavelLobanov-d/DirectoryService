using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.ValueObjects;
using Xunit;
using static FileService.UnitTests.MediaAssetsTestData;

namespace FileService.UnitTests.StateMachine;

public sealed class MediaAssetCreationTests
{
    [Fact]
    public void TemporaryAsset_CannotHaveTarget()
    {
        var result = MediaAsset.Create(
            MediaPurpose.UserAvatar,
            FileName.Create("avatar.png").Value,
            MimeType.Create("image/png").Value,
            MediaSize.Create(1024).Value,
            UploaderId.Create(Guid.CreateVersion7()).Value,
            Target(),
            isTemporary: true,
            TimeSpan.FromHours(24),
            Now);

        Assert.True(result.IsFailure);
        Assert.Equal("media.target.temporary_conflict", result.Error.Code);
    }

    [Fact]
    public void NonTemporaryAsset_RequiresTarget()
    {
        var result = MediaAsset.Create(
            MediaPurpose.UserAvatar,
            FileName.Create("avatar.png").Value,
            MimeType.Create("image/png").Value,
            MediaSize.Create(1024).Value,
            UploaderId.Create(Guid.CreateVersion7()).Value,
            target: null,
            isTemporary: false,
            TimeSpan.FromHours(24),
            Now);

        Assert.True(result.IsFailure);
        Assert.Equal("media.target.required", result.Error.Code);
    }

    [Fact]
    public void Creation_RejectsContentTypeNotAllowedByPolicy()
    {
        var result = MediaAsset.Create(
            MediaPurpose.UserAvatar,
            FileName.Create("avatar.pdf").Value,
            MimeType.Create("application/pdf").Value,
            MediaSize.Create(1024).Value,
            UploaderId.Create(Guid.CreateVersion7()).Value,
            Target(),
            isTemporary: false,
            TimeSpan.FromHours(24),
            Now);

        Assert.True(result.IsFailure);
        Assert.Equal("media.policy.content_type_not_allowed", result.Error.Code);
    }

    [Fact]
    public void Creation_RejectsSizeAbovePolicyLimit()
    {
        var result = MediaAsset.Create(
            MediaPurpose.UserAvatar,
            FileName.Create("avatar.png").Value,
            MimeType.Create("image/png").Value,
            MediaSize.Create(6 * 1024 * 1024).Value,
            UploaderId.Create(Guid.CreateVersion7()).Value,
            Target(),
            isTemporary: false,
            TimeSpan.FromHours(24),
            Now);

        Assert.True(result.IsFailure);
        Assert.Equal("media.policy.size_exceeded", result.Error.Code);
    }

    [Fact]
    public void Creation_RejectsNonPositiveTemporaryLifetime()
    {
        var result = MediaAsset.Create(
            MediaPurpose.UserAvatar,
            FileName.Create("avatar.png").Value,
            MimeType.Create("image/png").Value,
            MediaSize.Create(1024).Value,
            UploaderId.Create(Guid.CreateVersion7()).Value,
            target: null,
            isTemporary: true,
            TimeSpan.Zero,
            Now);

        Assert.True(result.IsFailure);
        Assert.Equal("media.temporary_lifetime.invalid", result.Error.Code);
    }

    [Theory]
    [InlineData(MediaPurpose.UserAvatar, typeof(ImageMediaAsset))]
    [InlineData(MediaPurpose.CourseCover, typeof(ImageMediaAsset))]
    [InlineData(MediaPurpose.MarkdownImage, typeof(ImageMediaAsset))]
    [InlineData(MediaPurpose.Attachment, typeof(DocumentMediaAsset))]
    [InlineData(MediaPurpose.VideoLesson, typeof(VideoMediaAsset))]
    public void Creation_SelectsSubtypeFromPolicy(MediaPurpose purpose, Type expectedType)
    {
        string contentType = purpose == MediaPurpose.VideoLesson ? "video/mp4" : "image/png";
        if (purpose == MediaPurpose.Attachment)
            contentType = "application/pdf";

        var result = MediaAsset.Create(
            purpose,
            FileName.Create("file.bin").Value,
            MimeType.Create(contentType).Value,
            MediaSize.Create(1024).Value,
            UploaderId.Create(Guid.CreateVersion7()).Value,
            Target(),
            isTemporary: false,
            TimeSpan.FromHours(24),
            Now);

        Assert.True(result.IsSuccess);
        Assert.IsType(expectedType, result.Value);
    }
}
