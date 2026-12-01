namespace DirectoryService.Contracts.Statistics;

public record StatisticaResponse(
    Guid Id,
    Guid ObjectId,
    string ObjectTypeName,
    string UserName,
    int Level,
    int Action,
    string Description,
    DateTime DateTime,
    Guid? ParentId,
    string? ParentTypeName);
