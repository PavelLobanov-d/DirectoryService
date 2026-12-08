namespace FileService.WEB.Contracts;

public sealed record MultipartCompleteRequest(
    Guid MediaAssetId,
    string? UploadId,
    IReadOnlyList<MultipartPartRequest>? Parts);
