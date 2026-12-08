using System.Net;
using Amazon.S3;
using FileService.Infrastructure.S3;
using Xunit;

namespace FileService.UnitTests.Storage;

public sealed class S3ErrorMapperTests
{
    [Theory]
    [InlineData("NoSuchBucket")]
    [InlineData("NoSuchKey")]
    [InlineData("AccessDenied")]
    [InlineData("InvalidPart")]
    [InlineData("InvalidArgument")]
    public void ToError_DoesNotExposeS3Message(string errorCode)
    {
        var exception = new AmazonS3Exception("internal endpoint and credential details")
        {
            ErrorCode = errorCode,
            StatusCode = HttpStatusCode.BadRequest,
        };

        var error = S3ErrorMapper.ToError(exception);

        Assert.DoesNotContain("internal endpoint", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("credential", error.Message, StringComparison.OrdinalIgnoreCase);
    }
}
