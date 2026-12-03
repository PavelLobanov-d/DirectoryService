
namespace DirectoryService.Core.Departments.Queries.Tree;

public record GetDepartmentTreeCommand(bool? IsDeleted = null) : ICommand;

public record GetDepartmentChildrenCommand(
    Guid DepartmentId,
    bool? IsDeleted = null) : ICommand;

public record GetDepartmentAncestorsCommand(
    Guid DepartmentId,
    bool? IsDeleted = null) : ICommand;

public record SearchDepartmentTreeCommand(
    string Query,
    bool? IsDeleted = null) : ICommand;
