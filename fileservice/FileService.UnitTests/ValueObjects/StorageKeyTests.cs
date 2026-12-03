using FileService.Domain.MediaAssets.Storage;
using Xunit;

namespace FileService.UnitTests.ValueObjects;

public sealed class StorageKeyTests
{
    [Theory]
    [InlineData("media/2026/avatar.png")]
    [InlineData("files/user-avatars/01HX/cover.webp")]
    [InlineData("a/b-c_d.e")]
    [InlineData("single-segment")]
    public void Create_AcceptsSafeRelativeKeys(string value)
    {
        var result = StorageKey.Create(value);

        Assert.True(result.IsSuccess);
        Assert.Equal(value, result.Value.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RejectsEmptyValue(string? value)
    {
        var result = StorageKey.Create(value);

        Assert.True(result.IsFailure);
        Assert.Equal("media.storage_key.required", result.Error.Code);
    }

    [Theory]
    [InlineData("/media/avatar.png")]
    [InlineData("media/avatar.png/")]
    [InlineData("media//avatar.png")]
    [InlineData("media/./avatar.png")]
    [InlineData("media/../avatar.png")]
    [InlineData("../avatar.png")]
    [InlineData("media\\avatar.png")]
    [InlineData("C:/media/avatar.png")]
    [InlineData("media/%2e%2e/avatar.png")]
    [InlineData("media/avatar file.png")]
    public void Create_RejectsUnsafeKeys(string value)
    {
        var result = StorageKey.Create(value);

        Assert.True(result.IsFailure);
        Assert.Contains("media.storage_key", result.Error.Code, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_RejectsTooLongKey()
    {
        string value = "media/" + new string('a', StorageKey.MaxLength);

        var result = StorageKey.Create(value);

        Assert.True(result.IsFailure);
        Assert.Equal("media.storage_key.too_long", result.Error.Code);
    }
}
