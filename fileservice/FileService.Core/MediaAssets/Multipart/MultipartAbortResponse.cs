namespace FileService.Core.MediaAssets.Multipart;

public sealed record MultipartAbortResponse(Guid MediaAssetId, string Status);
