using Shared.Core.Abstractions;

namespace FileService.Core.MediaAssets.Upload;

public sealed record CompleteUploadCommand(Guid FileId) : ICommand;
