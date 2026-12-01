namespace DirectoryService.Core.Locations.Queries.GetById;

public record LocationGetByIdCommand(Guid LocationId, bool? IsDeleted = null) : ICommand;
