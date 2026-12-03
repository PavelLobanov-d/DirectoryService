namespace DirectoryService.Core.Departments.Commands.Restore;

public record RestoreDepartmentCommand(Guid DepartmentId) : ICommand;
