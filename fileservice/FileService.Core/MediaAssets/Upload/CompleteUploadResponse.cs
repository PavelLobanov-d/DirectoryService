namespace FileService.Core.MediaAssets.Upload;

public sealed record CompleteUploadResponse(
    Guid FileId,
    string Status,
    long SizeBytes,
    string ContentType,
    string StorageKey,
    string ETag,
    string ChecksumSha256,
    DateTime CompletedAtUtc);
