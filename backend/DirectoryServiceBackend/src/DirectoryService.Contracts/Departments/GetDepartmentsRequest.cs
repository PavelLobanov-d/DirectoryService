using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DirectoryService.Contracts.Departments;

public record GetDepartmentsRequest(
    string? Search,
    string? SortBy,
    string? SortDir,
    int? Page,
    int? PageSize,
    bool? IsDeleted,
    Guid[]? ExcludedIds);
