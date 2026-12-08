using FileService.Core.Storage;

namespace FileService.Core.MediaAssets.Multipart;

public sealed record MultipartStartResponse(
    Guid MediaAssetId,
    string UploadId,
    long ChunkSizeBytes,
    IReadOnlyList<MultipartUploadPart> Parts);
