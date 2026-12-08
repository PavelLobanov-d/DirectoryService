namespace FileService.Contracts;

public sealed record FileContentUrl(
    Guid FileId,
    string Url,
    string Method,
    DateTime ExpiresAtUtc);
