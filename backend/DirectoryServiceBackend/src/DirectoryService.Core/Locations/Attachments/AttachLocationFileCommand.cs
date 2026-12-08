using Shared.Core.Abstractions;

namespace DirectoryService.Core.Locations.Attachments;

public sealed record AttachLocationFileCommand(
    Guid LocationId,
    Guid MediaAssetId,
    string? Kind = null) : ICommand;
