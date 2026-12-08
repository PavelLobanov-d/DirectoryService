using Shared.Core.Abstractions;

namespace FileService.Core.MediaAssets.Get;

public sealed record GetMediaFileQuery(Guid FileId) : ICommand;
