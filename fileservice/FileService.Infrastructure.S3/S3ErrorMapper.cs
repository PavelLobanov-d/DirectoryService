using System.Net;
using Amazon.S3;
using FileService.Domain;
using Shared.Kernel.ErrorsShared;

namespace FileService.Infrastructure.S3;

internal static class S3ErrorMapper
{
    public static Error ToError(Exception exception) => exception switch
    {
        AmazonS3Exception { ErrorCode: "NoSuchBucket" } =>
            FileErrors.BucketNotFound(null),

        AmazonS3Exception { ErrorCode: "NoSuchKey" or "NotFound" } =>
            FileErrors.ObjectNotFound(null),

        AmazonS3Exception { ErrorCode: "NoSuchUpload" } =>
            FileErrors.MultipartUploadNotFound(),

        AmazonS3Exception { ErrorCode: "AccessDenied" or "InvalidAccessKeyId" or "SignatureDoesNotMatch" } =>
            FileErrors.AccessDenied(null),

        AmazonS3Exception { ErrorCode: "InvalidArgument" or "InvalidRequest" } =>
            FileErrors.ValidationFailed(null),

        AmazonS3Exception { ErrorCode: "InvalidPart" or "InvalidPartOrder" or "EntityTooSmall" } =>
            FileErrors.MultipartPartsRejected(),

        AmazonS3Exception { StatusCode: HttpStatusCode.NotFound } =>
            FileErrors.ObjectNotFound(null),

        AmazonS3Exception { StatusCode: HttpStatusCode.Forbidden } =>
            FileErrors.AccessDenied(null),

        AmazonS3Exception { StatusCode: HttpStatusCode.BadRequest } =>
            FileErrors.ValidationFailed(null),

        OperationCanceledException =>
            FileErrors.OperationCanceled(null),

        HttpRequestException or TimeoutException =>
            FileErrors.NetworkIssue(null),

        _ => FileErrors.Unknown(null),
    };
}
