
namespace DirectoryService.Core.Departments.Queries.Tree;

public record GetDepartmentTreeCommand(bool IncludeDeleted = false) : ICommand;

public record GetDepartmentChildrenCommand(
    Guid DepartmentId,
    bool IncludeDeleted = false) : ICommand;

public record GetDepartmentAncestorsCommand(Guid DepartmentId) : ICommand;

public record SearchDepartmentTreeCommand(
    string Query,
    bool IncludeDeleted = false) : ICommand;
