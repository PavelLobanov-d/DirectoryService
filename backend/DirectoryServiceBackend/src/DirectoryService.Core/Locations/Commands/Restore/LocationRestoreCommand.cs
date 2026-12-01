namespace DirectoryService.Core.Locations.Commands.Restore;

public record LocationRestoreCommand(Guid LocationId) : ICommand;
