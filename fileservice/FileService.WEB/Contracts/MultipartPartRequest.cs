namespace FileService.WEB.Contracts;

public sealed record MultipartPartRequest(int PartNumber, string? ETag);
