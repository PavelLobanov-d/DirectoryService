namespace FileService.Contracts;

public sealed record FileServiceErrorPayload(
    string Code,
    string Message,
    FileServiceErrorType Type,
    string? InvalidField,
    Guid? InvalidGuid);
