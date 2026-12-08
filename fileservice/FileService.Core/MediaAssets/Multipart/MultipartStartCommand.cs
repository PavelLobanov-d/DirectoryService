using FileService.Domain.MediaAssets;
using Shared.Core.Abstractions;

namespace FileService.Core.MediaAssets.Multipart;

public sealed record MultipartStartCommand(
    MediaPurpose Purpose,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    Guid? UploadedBy,
    string? TargetEntityType,
    Guid? TargetEntityId,
    bool? IsTemporary) : ICommand;
