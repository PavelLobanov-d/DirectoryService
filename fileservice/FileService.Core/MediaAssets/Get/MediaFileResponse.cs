namespace FileService.Core.MediaAssets.Get;

public sealed record MediaFileResponse(
    Guid FileId,
    string FileName,
    string Status,
    string ContentType,
    long SizeBytes,
    string Purpose,
    bool IsTemporary,
    string? TargetEntityType,
    Guid? TargetEntityId,
    DateTime CreatedAtUtc,
    string? DownloadUrl,
    string? Method,
    DateTime? ExpiresAtUtc);
