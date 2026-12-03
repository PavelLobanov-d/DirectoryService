using FileService.Domain.MediaAssets.ValueObjects;
using Xunit;

namespace FileService.UnitTests.ValueObjects;

public sealed class FileNameTests
{
    [Theory]
    [InlineData("avatar.png")]
    [InlineData("Course Cover 2026.webp")]
    [InlineData("document_final-v2.pdf")]
    [InlineData("файл.txt")]
    public void Create_AcceptsSafeNames(string value)
    {
        var result = FileName.Create(value);

        Assert.True(result.IsSuccess);
        Assert.Equal(value, result.Value.Value);
    }

    [Fact]
    public void Create_TrimsSurroundingSpaces()
    {
        var result = FileName.Create("  avatar.png  ");

        Assert.True(result.IsSuccess);
        Assert.Equal("avatar.png", result.Value.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RejectsEmptyNames(string? value)
    {
        var result = FileName.Create(value);

        Assert.True(result.IsFailure);
        Assert.Equal("media.file_name.required", result.Error.Code);
    }

    [Fact]
    public void Create_RejectsTooLongName()
    {
        var result = FileName.Create(new string('a', FileName.MaxLength + 1));

        Assert.True(result.IsFailure);
        Assert.Equal("media.file_name.too_long", result.Error.Code);
    }

    [Theory]
    [InlineData("../secret.png")]
    [InlineData("folder/avatar.png")]
    [InlineData("folder\\avatar.png")]
    [InlineData("avatar..png")]
    [InlineData(".")]
    [InlineData("..")]
    public void Create_RejectsPathTraversal(string value)
    {
        var result = FileName.Create(value);

        Assert.True(result.IsFailure);
        Assert.Contains("media.file_name", result.Error.Code, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("CON")]
    [InlineData("CON.txt")]
    [InlineData("LPT1.pdf")]
    public void Create_RejectsReservedWindowsNames(string value)
    {
        var result = FileName.Create(value);

        Assert.True(result.IsFailure);
        Assert.Equal("media.file_name.reserved", result.Error.Code);
    }

    [Fact]
    public void Create_RejectsControlCharacters()
    {
        var result = FileName.Create("avatar\u0001.png");

        Assert.True(result.IsFailure);
        Assert.Equal("media.file_name.control_character", result.Error.Code);
    }

    [Theory]
    [InlineData("avatar.")]
    public void Create_RejectsTrailingDotOrSpace(string value)
    {
        var result = FileName.Create(value);

        Assert.True(result.IsFailure);
        Assert.Equal("media.file_name.invalid_ending", result.Error.Code);
    }
}
