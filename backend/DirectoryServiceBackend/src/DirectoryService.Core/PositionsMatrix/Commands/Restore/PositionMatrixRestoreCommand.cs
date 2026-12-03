namespace DirectoryService.Core.PositionsMatrix.Commands.Restore;

public record PositionMatrixRestoreCommand(Guid PositionMatrixId) : ICommand;
