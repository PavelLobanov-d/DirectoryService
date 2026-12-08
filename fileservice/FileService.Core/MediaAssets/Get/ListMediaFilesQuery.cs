using Shared.Core.Abstractions;

namespace FileService.Core.MediaAssets.Get;

public sealed record ListMediaFilesQuery(
    string? TargetEntityType,
    Guid? TargetEntityId) : ICommand;
