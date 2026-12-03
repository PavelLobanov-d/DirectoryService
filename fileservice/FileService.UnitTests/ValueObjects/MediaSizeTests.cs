using FileService.Domain.MediaAssets.ValueObjects;
using Xunit;

namespace FileService.UnitTests.ValueObjects;

public sealed class MediaSizeTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(1024)]
    [InlineData(MediaSize.MaxAllowedBytes)]
    public void Create_AcceptsPositiveSize(long value)
    {
        var result = MediaSize.Create(value);

        Assert.True(result.IsSuccess);
        Assert.Equal(value, result.Value.Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(long.MinValue)]
    public void Create_RejectsNonPositiveSize(long value)
    {
        var result = MediaSize.Create(value);

        Assert.True(result.IsFailure);
        Assert.Equal("media.size.positive", result.Error.Code);
    }

    [Fact]
    public void Create_RejectsSizeAboveGlobalLimit()
    {
        var result = MediaSize.Create(MediaSize.MaxAllowedBytes + 1);

        Assert.True(result.IsFailure);
        Assert.Equal("media.size.too_large", result.Error.Code);
    }
}
