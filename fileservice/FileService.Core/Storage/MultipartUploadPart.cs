namespace FileService.Core.Storage;

public sealed record MultipartUploadPart(int PartNumber, string UploadUrl, DateTime ExpiresAtUtc);
