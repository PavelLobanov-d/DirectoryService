using FileService.Domain.MediaAssets;
using Shared.Core.Abstractions;

namespace FileService.Core.MediaAssets.Register;

public sealed record RegisterMediaAssetCommand(
    MediaPurpose Purpose,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    Guid UploadedBy,
    string? TargetEntityType,
    Guid? TargetEntityId,
    bool IsTemporary) : ICommand;
