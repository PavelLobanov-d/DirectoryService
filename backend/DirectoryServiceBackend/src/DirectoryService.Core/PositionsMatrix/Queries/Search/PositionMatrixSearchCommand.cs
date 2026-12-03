namespace DirectoryService.Core.PositionsMatrix.Queries.Search;

public record PositionMatrixSearchCommand(string Query, bool? IsDeleted = null) : ICommand;
