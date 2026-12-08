using Shared.Core.Abstractions;

namespace FileService.Core.MediaAssets.Multipart;

public sealed record MultipartAbortCommand(
    Guid MediaAssetId,
    string? UploadId) : ICommand;
