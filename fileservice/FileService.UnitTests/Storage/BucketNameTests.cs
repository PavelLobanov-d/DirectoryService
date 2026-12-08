using FileService.Domain.MediaAssets.Storage;
using Xunit;

namespace FileService.UnitTests.Storage;

public sealed class BucketNameTests
{
    [Theory]
    [InlineData("pictures")]
    [InlineData("my-bucket")]
    [InlineData("my.bucket")]
    [InlineData("abc")]
    [InlineData("media-2026.12")]
    public void Create_AcceptsValidNames(string value)
    {
        var result = BucketName.Create(value);

        Assert.True(result.IsSuccess);
        Assert.Equal(value, result.Value.Value);
    }

    [Fact]
    public void Create_TrimsSurroundingSpaces()
    {
        var result = BucketName.Create("  pictures  ");

        Assert.True(result.IsSuccess);
        Assert.Equal("pictures", result.Value.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RejectsEmptyName(string? value)
    {
        var result = BucketName.Create(value);

        Assert.True(result.IsFailure);
        Assert.Equal("storage.bucket.required", result.Error.Code);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("Pictures")]
    [InlineData("my_bucket")]
    [InlineData("-bucket")]
    [InlineData("bucket-")]
    [InlineData(".bucket")]
    [InlineData("bucket.")]
    [InlineData("my..bucket")]
    [InlineData("192.168.1.1")]
    [InlineData("bucket/name")]
    [InlineData("../bucket")]
    public void Create_RejectsInvalidNames(string value)
    {
        var result = BucketName.Create(value);

        Assert.True(result.IsFailure);
        Assert.StartsWith("storage.bucket", result.Error.Code, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_RejectsTooLongName()
    {
        string value = "a" + new string('b', BucketName.MaxLength);

        var result = BucketName.Create(value);

        Assert.True(result.IsFailure);
        Assert.Equal("storage.bucket.length", result.Error.Code);
    }
}
