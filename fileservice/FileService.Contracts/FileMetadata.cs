namespace FileService.Contracts;

public sealed record FileMetadata(
    Guid FileId,
    string FileName,
    string Status,
    string ContentType,
    long SizeBytes,
    string Purpose,
    bool IsTemporary,
    string? TargetEntityType,
    Guid? TargetEntityId,
    DateTime CreatedAtUtc);
