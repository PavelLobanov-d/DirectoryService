namespace DirectoryService.Contracts.PositionsMatrix;

public record GetPositionsMatrixRequest(
    string? Search,
    string? SortBy,
    string? SortDir,
    int? Page,
    int? PageSize,
    bool? IsDeleted,
    Guid[]? ExcludedIds
);
