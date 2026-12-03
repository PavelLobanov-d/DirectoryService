using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;
using Xunit;

namespace FileService.UnitTests.ValueObjects;

public sealed class StorageMetadataTests
{
    [Fact]
    public void ContentChecksum_AcceptsSha256Hex()
    {
        var result = ContentChecksum.Create(new string('A', ContentChecksum.Length));

        Assert.True(result.IsSuccess);
        Assert.Equal(new string('a', ContentChecksum.Length), result.Value.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz")]
    public void ContentChecksum_RejectsInvalidValue(string? value)
    {
        var result = ContentChecksum.Create(value);

        Assert.True(result.IsFailure);
        Assert.Contains("media.checksum", result.Error.Code, StringComparison.Ordinal);
    }

    [Fact]
    public void StorageETag_AcceptsQuotedValue()
    {
        var result = StorageETag.Create("\"5d41402abc4b2a76b9719d911017c592\"");

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("bad etag")]
    [InlineData("bad\netag")]
    public void StorageETag_RejectsInvalidValue(string? value)
    {
        var result = StorageETag.Create(value);

        Assert.True(result.IsFailure);
        Assert.Contains("media.etag", result.Error.Code, StringComparison.Ordinal);
    }

    [Fact]
    public void UploaderId_RejectsEmptyGuid()
    {
        var result = UploaderId.Create(Guid.Empty);

        Assert.True(result.IsFailure);
        Assert.Equal("media.uploader.required", result.Error.Code);
    }

    [Fact]
    public void MediaStorageObject_RejectsEmptyAssetId()
    {
        var result = MediaStorageObject.Create(
            new MediaAssetId(Guid.Empty),
            StorageKey.Create("media/avatar.png").Value,
            ContentChecksum.Create(new string('a', ContentChecksum.Length)).Value,
            StorageETag.Create("\"etag\"").Value,
            MimeType.Create("image/png").Value,
            MediaSize.Create(1024).Value,
            DateTime.UtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal("media.storage_object.asset_id_required", result.Error.Code);
    }
}
