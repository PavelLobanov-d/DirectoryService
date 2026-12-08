namespace DirectoryService.Contracts.Locations;

public record GetLocationResponse(
    Guid Id,
    string Name,
    string Address,
    DateTime CreatedAt,
    DateTime? DeletedAt,
    List<Guid> DepartmentIds,
    List<LocationAttachmentResponse> Attachments);
