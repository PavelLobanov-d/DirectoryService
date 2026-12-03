using FileService.Domain.MediaAssets.ValueObjects;
using Xunit;

namespace FileService.UnitTests.ValueObjects;

public sealed class EntityReferenceTests
{
    [Fact]
    public void Create_NormalizesEntityType()
    {
        var result = ExternalEntityType.Create("  Course  ");

        Assert.True(result.IsSuccess);
        Assert.Equal("course", result.Value.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RejectsEmptyEntityType(string? value)
    {
        var result = ExternalEntityType.Create(value);

        Assert.True(result.IsFailure);
        Assert.Equal("media.entity_type.required", result.Error.Code);
    }

    [Theory]
    [InlineData("Course Cover")]
    [InlineData("1course")]
    [InlineData("course/cover")]
    [InlineData("-course")]
    public void Create_RejectsInvalidEntityType(string value)
    {
        var result = ExternalEntityType.Create(value);

        Assert.True(result.IsFailure);
        Assert.Equal("media.entity_type.invalid", result.Error.Code);
    }

    [Fact]
    public void Create_RejectsEmptyTargetId()
    {
        var result = EntityReference.Create(
            ExternalEntityType.Create("course").Value,
            Guid.Empty);

        Assert.True(result.IsFailure);
        Assert.Equal("media.entity_reference.id_required", result.Error.Code);
    }

    [Fact]
    public void Create_AcceptsValidReference()
    {
        Guid id = Guid.CreateVersion7();

        var result = EntityReference.Create(ExternalEntityType.Create("course").Value, id);

        Assert.True(result.IsSuccess);
        Assert.Equal("course", result.Value.Type.Value);
        Assert.Equal(id, result.Value.Id);
    }
}
