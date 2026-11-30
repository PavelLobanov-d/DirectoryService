namespace DirectoryService.Core.PositionsMatrix.Queries.Search;

public record PositionMatrixSearchCommand(string Query) : ICommand;
