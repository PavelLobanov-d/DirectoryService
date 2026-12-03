

namespace DirectoryService.Contracts.PositionsMatrix;

public record GetPositionMatrixResponse
(
    Guid Id,
    string Name,
    string Path,
    Guid? ParentId,
    DateTime? DeletedAt,
    DateTime? UpdatedAt,
    List<Guid> ChildsIds
);
