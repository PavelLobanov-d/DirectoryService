using Shared.Core.Abstractions;

namespace DirectoryService.Core.Locations.Attachments;

public sealed record DeleteLocationFileCommand(
    Guid LocationId,
    Guid AttachmentId) : ICommand;
