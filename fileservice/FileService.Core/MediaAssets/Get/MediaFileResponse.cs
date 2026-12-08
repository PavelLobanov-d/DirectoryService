namespace FileService.Core.MediaAssets.Get;

public sealed record MediaFileResponse(
    Guid FileId,
    string FileName,
    string Status,
    string ContentType,
    long SizeBytes,
    string DownloadUrl,
    string Method,
    DateTime ExpiresAtUtc);
