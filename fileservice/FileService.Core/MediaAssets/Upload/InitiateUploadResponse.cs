namespace FileService.Core.MediaAssets.Upload;

public sealed record InitiateUploadResponse(
    Guid FileId,
    string UploadUrl,
    string Method,
    DateTime ExpiresAtUtc,
    IReadOnlyDictionary<string, string> Headers);
