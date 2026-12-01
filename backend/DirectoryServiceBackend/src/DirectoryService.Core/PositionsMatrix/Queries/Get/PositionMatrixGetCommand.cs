using DirectoryService.Contracts.PositionsMatrix;

namespace DirectoryService.Core.PositionsMatrix.Queries.Get;

public record PositionMatrixGetCommand(GetPositionsMatrixRequest Request) : ICommand;
