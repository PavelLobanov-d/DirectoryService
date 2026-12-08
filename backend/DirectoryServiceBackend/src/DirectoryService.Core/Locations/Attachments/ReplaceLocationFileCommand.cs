using Shared.Core.Abstractions;

namespace DirectoryService.Core.Locations.Attachments;

public sealed record ReplaceLocationFileCommand(
    Guid LocationId,
    Guid AttachmentId,
    Guid MediaAssetId) : ICommand;
