namespace FileService.Core.Storage;

public sealed record PresignedUrl(string Url, DateTime ExpiresAtUtc);
