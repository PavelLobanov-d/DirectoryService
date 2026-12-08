namespace FileService.WEB.Contracts;

public sealed record MultipartAbortRequest(
    Guid MediaAssetId,
    string? UploadId);
