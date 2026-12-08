namespace FileService.Contracts;

public sealed record GetFilesByTargetRequest(
    string TargetEntityType,
    Guid TargetEntityId,
    int Page = 1,
    int PageSize = 20);
