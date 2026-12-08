namespace FileService.Contracts;

public sealed record FileState(
    Guid FileId,
    string Status,
    bool IsReady,
    bool HasContentUrl);
