namespace FileService.Contracts;

public sealed record FileServiceEnvelope<T>(
    T? Result,
    IReadOnlyList<FileServiceErrorPayload>? Errors,
    bool IsError,
    DateTime TimeGenerated);
