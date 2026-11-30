namespace DirectoryService.Contracts.PositionsMatrix;

public record PositionMatrixAncestorResponse(
    Guid Id,
    string Name,
    string Path,
    int Depth);

public record PositionMatrixTreeSearchItemResponse(
    Guid Id,
    string Name,
    string Path,
    int Depth,
    bool HasChildren,
    int ChildrenCount,
    List<PositionMatrixAncestorResponse> Ancestors);
