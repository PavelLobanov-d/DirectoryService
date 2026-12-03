
namespace DirectoryService.Core.Departments.Queries.GetByParentId;

public record GetDepartmentByParentIdCommand(Guid ParentDepartmentId, bool? IncludeDeleted): ICommand;
