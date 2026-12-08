using Shared.Core.Abstractions;

namespace FileService.Core.MediaAssets.Lifecycle;

public sealed record DeleteMediaFileCommand(Guid FileId) : ICommand;
