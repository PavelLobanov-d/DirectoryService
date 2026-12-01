using DirectoryService.Contracts;
using DirectoryService.Contracts.Departments;

namespace DirectoryService.Core.Departments.Queries.Get;

public record GetDepartmentCommand(GetDepartmentsRequest Request): ICommand;
