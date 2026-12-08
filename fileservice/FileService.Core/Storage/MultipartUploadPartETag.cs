namespace FileService.Core.Storage;

public sealed record MultipartUploadPartETag(int PartNumber, string ETag);
