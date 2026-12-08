using FileService.Core.Storage;
using Shared.Core.Abstractions;

namespace FileService.Core.MediaAssets.Multipart;

public sealed record MultipartCompleteCommand(
    Guid MediaAssetId,
    string? UploadId,
    IReadOnlyList<MultipartUploadPartETag> Parts) : ICommand;
