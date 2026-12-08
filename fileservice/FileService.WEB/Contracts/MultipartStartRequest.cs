namespace FileService.WEB.Contracts;

public sealed record MultipartStartRequest(
    string? FileName,
    string? ContentType,
    long SizeBytes,
    string? Purpose,
    Guid? UploadedBy,
    string? TargetEntityType,
    Guid? TargetEntityId,
    bool? IsTemporary);
