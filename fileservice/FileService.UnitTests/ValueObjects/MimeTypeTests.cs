using FileService.Domain.MediaAssets.ValueObjects;
using Xunit;

namespace FileService.UnitTests.ValueObjects;

public sealed class MimeTypeTests
{
    [Theory]
    [InlineData("image/png", "image/png")]
    [InlineData("IMAGE/PNG", "image/png")]
    [InlineData("  application/pdf  ", "application/pdf")]
    [InlineData("video/mp4", "video/mp4")]
    [InlineData("application/vnd.openxmlformats-officedocument.wordprocessingml.document", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    public void Create_NormalizesValidMimeTypes(string value, string expected)
    {
        var result = MimeType.Create(value);

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.Value.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RejectsEmptyValue(string? value)
    {
        var result = MimeType.Create(value);

        Assert.True(result.IsFailure);
        Assert.Equal("media.mime_type.required", result.Error.Code);
    }

    [Theory]
    [InlineData("image")]
    [InlineData("image/")]
    [InlineData("/png")]
    [InlineData("image/png; charset=utf-8")]
    [InlineData("image/png extra")]
    [InlineData("image /png")]
    [InlineData("image/*")]
    public void Create_RejectsInvalidFormat(string value)
    {
        var result = MimeType.Create(value);

        Assert.True(result.IsFailure);
        Assert.Contains("media.mime_type", result.Error.Code, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_RejectsTooLongValue()
    {
        string value = new string('a', MimeType.MaxLength) + "/png";

        var result = MimeType.Create(value);

        Assert.True(result.IsFailure);
        Assert.Equal("media.mime_type.too_long", result.Error.Code);
    }
}
