namespace FileService.WEB.Contracts;

public sealed record InitiateUploadRequest(
    string? FileName,
    string? ContentType,
    long SizeBytes,
    string? Purpose,
    Guid? UploadedBy,
    string? TargetEntityType,
    Guid? TargetEntityId,
    bool? IsTemporary);
