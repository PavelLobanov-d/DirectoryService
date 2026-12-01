namespace DirectoryService.Contracts.Locations;

public record GetLocationsRequest(
    string? Search,
    int? MinDepartmentCount,
    string? SortBy,
    string? SortDir,
    int? Page,
    int? PageSize,
    bool? IsDeleted,
    Guid[]? DepartmentIds);
