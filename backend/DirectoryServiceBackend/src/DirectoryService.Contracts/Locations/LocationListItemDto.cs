namespace DirectoryService.Contracts.Locations;

public record LocationListItemDto(
    Guid Id,
    string Name,
    string Address,
    DateTime CreatedAt,
    DateTime? DeletedAt,
    int DepartmentCount);
