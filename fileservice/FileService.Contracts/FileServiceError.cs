namespace FileService.Contracts;

public sealed record FileServiceError(
    FileServiceErrorKind Kind,
    string Code,
    string Message,
    int? HttpStatusCode,
    bool IsTransient);
