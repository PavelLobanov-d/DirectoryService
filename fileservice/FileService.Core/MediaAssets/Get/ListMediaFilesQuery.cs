using Shared.Core.Abstractions;

namespace FileService.Core.MediaAssets.Get;

public sealed record ListMediaFilesQuery(
    string? TargetEntityType,
    Guid? TargetEntityId,
    int Page = 1,
    int PageSize = 20) : ICommand;
