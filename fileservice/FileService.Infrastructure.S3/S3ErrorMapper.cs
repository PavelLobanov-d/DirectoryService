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
            FileErrors.BucketNotFound(exception.Message),

        AmazonS3Exception { ErrorCode: "NoSuchKey" or "NotFound" } =>
            FileErrors.ObjectNotFound(exception.Message),

        AmazonS3Exception { ErrorCode: "NoSuchUpload" } =>
            FileErrors.MultipartUploadNotFound(),

        AmazonS3Exception { ErrorCode: "AccessDenied" or "InvalidAccessKeyId" or "SignatureDoesNotMatch" } =>
            FileErrors.AccessDenied(exception.Message),

        AmazonS3Exception { ErrorCode: "InvalidArgument" or "InvalidRequest" } =>
            FileErrors.ValidationFailed(exception.Message),

        AmazonS3Exception { ErrorCode: "InvalidPart" or "InvalidPartOrder" or "EntityTooSmall" } =>
            FileErrors.MultipartPartsInvalid(exception.Message),

        AmazonS3Exception { StatusCode: HttpStatusCode.NotFound } =>
            FileErrors.ObjectNotFound(exception.Message),

        AmazonS3Exception { StatusCode: HttpStatusCode.Forbidden } =>
            FileErrors.AccessDenied(exception.Message),

        AmazonS3Exception { StatusCode: HttpStatusCode.BadRequest } =>
            FileErrors.ValidationFailed(exception.Message),

        OperationCanceledException =>
            FileErrors.OperationCanceled(exception.Message),

        HttpRequestException or TimeoutException =>
            FileErrors.NetworkIssue(exception.Message),

        _ => FileErrors.Unknown(exception.Message),
    };
}
