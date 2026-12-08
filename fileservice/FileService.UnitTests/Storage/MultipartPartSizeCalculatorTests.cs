using FileService.Core.Storage;
using Xunit;

namespace FileService.UnitTests.Storage;

public sealed class MultipartPartSizeCalculatorTests
{
    private const long MiB = 1024L * 1024L;
    private const long GiB = 1024L * MiB;
    private const long TiB = 1024L * GiB;

    [Theory]
    [InlineData(1 * MiB, 5 * MiB, 1)]
    [InlineData(5 * MiB, 5 * MiB, 1)]
    [InlineData(5 * MiB + 1, 5 * MiB, 2)]
    [InlineData(11 * MiB, 5 * MiB, 3)]
    [InlineData(100 * MiB, 15 * MiB, 7)]
    [InlineData(1 * GiB, 64 * MiB, 16)]
    public void Calculate_ReturnsExpectedPlan(long sizeBytes, long expectedChunk, int expectedParts)
    {
        var result = MultipartPartSizeCalculator.Calculate(sizeBytes);

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedChunk, result.Value.ChunkSizeBytes);
        Assert.Equal(expectedParts, result.Value.PartCount);
    }

    [Fact]
    public void Calculate_RespectsMaximumObjectSizeAndPartLimit()
    {
        var result = MultipartPartSizeCalculator.Calculate(5 * TiB);

        Assert.True(result.IsSuccess);
        Assert.InRange(result.Value.ChunkSizeBytes, MultipartPartSizeCalculator.MinimumPartSize, MultipartPartSizeCalculator.MaximumPartSize);
        Assert.InRange(result.Value.PartCount, 1, MultipartPartSizeCalculator.MaximumParts);
        Assert.True(result.Value.ChunkSizeBytes * result.Value.PartCount >= 5 * TiB);
    }

    [Fact]
    public void Calculate_IsDeterministic()
    {
        long size = 123 * MiB + 4567;

        var first = MultipartPartSizeCalculator.Calculate(size);
        var second = MultipartPartSizeCalculator.Calculate(size);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(first.Value, second.Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(5 * TiB + 1)]
    public void Calculate_RejectsInvalidSize(long sizeBytes)
    {
        var result = MultipartPartSizeCalculator.Calculate(sizeBytes);

        Assert.True(result.IsFailure);
        Assert.StartsWith("media.multipart.size_", result.Error.Code, StringComparison.Ordinal);
    }

    [Fact]
    public void Calculate_NeverReturnsPartBelowMinimumForNonLastPart()
    {
        long size = 11 * MiB;

        var result = MultipartPartSizeCalculator.Calculate(size);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.ChunkSizeBytes >= MultipartPartSizeCalculator.MinimumPartSize);

        long lastPartSize = size - (result.Value.PartCount - 1) * result.Value.ChunkSizeBytes;

        Assert.InRange(lastPartSize, 1, result.Value.ChunkSizeBytes);
    }
}
