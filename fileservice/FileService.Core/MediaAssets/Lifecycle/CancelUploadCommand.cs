using Shared.Core.Abstractions;

namespace FileService.Core.MediaAssets.Lifecycle;

public sealed record CancelUploadCommand(Guid FileId) : ICommand;
