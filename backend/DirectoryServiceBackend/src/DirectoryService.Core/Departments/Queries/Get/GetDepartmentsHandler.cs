using System.Data;
using CSharpFunctionalExtensions;
using Dapper;
using DirectoryService.Contracts.Departments;
using DirectoryService.Core.Database;
using Microsoft.Extensions.Logging;

namespace DirectoryService.Core.Departments.Queries.Get;

public class GetDepartmentsHandler : ICommandHandler<GetDepartmentsResponse, GetDepartmentCommand>
{
    private const int DEFAULT_PAGE_SIZE = 20;
    private const int MAX_PAGE_SIZE = 100;

    private static readonly IReadOnlyDictionary<string, string> SortExpressions =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["name"] = "lower(fd.name)",
            ["slug"] = "lower(fd.slug)",
            ["path"] = "fd.path::text",
            ["updatedat"] = "fd.updated_at",
            ["updated_at"] = "fd.updated_at",
            ["deletedat"] = "fd.deleted_at",
            ["deleted_at"] = "fd.deleted_at",
        };

    private const string FilteredDepartmentsCte = """
        WITH excluded_paths AS (
            SELECT ex.path
            FROM departments AS ex
            WHERE ex.id = ANY(@excludedIds)
        ),
        filtered_departments AS (
            SELECT fd.id,
                   fd.name,
                   fd.slug,
                   fd.path,
                   fd.parentid,
                   fd.updated_at,
                   fd.deleted_at
            FROM departments AS fd
            WHERE ((@isDeleted IS NULL AND fd.deleted_at IS NULL) OR (fd.deleted_at IS NOT NULL) = @isDeleted)
              AND NOT EXISTS (
                  SELECT 1
                  FROM excluded_paths ep
                  WHERE fd.path <@ ep.path
              )
              AND (
                  @searchPattern IS NULL
                  OR fd.name ILIKE @searchPattern ESCAPE '\'
                  OR fd.slug ILIKE @searchPattern ESCAPE '\'
                  OR fd.path::text ILIKE @searchPattern ESCAPE '\'
              )
        )
        """;

    private readonly IDbConnectionFactory _connectionFactory;
    private readonly ILogger<GetDepartmentsHandler> _logger;

    public GetDepartmentsHandler(
        IDbConnectionFactory connectionFactory,
        ILogger<GetDepartmentsHandler> logger)
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    public async Task<Result<GetDepartmentsResponse, Errors>> ExecuteAsync(
        GetDepartmentCommand command,
        CancellationToken cancellationToken = default)
    {
        GetDepartmentsRequest request = command.Request;

        int page = request.Page ?? 1;
        if (page < 1)
            return GeneralErrors.ValueIsInvalid(nameof(request.Page)).ToErrors();

        int pageSize = request.PageSize ?? DEFAULT_PAGE_SIZE;
        if (pageSize is < 1 or > MAX_PAGE_SIZE)
            return GeneralErrors.ValueIsInvalid(nameof(request.PageSize)).ToErrors();

        string sortBy = request.SortBy?.Trim() ?? "name";
        if (!SortExpressions.TryGetValue(sortBy, out string? sortExpression))
            return GeneralErrors.ValueIsInvalid(nameof(request.SortBy)).ToErrors();

        string sortDir = request.SortDir?.Trim().ToLowerInvariant() ?? "asc";
        string sqlSortDirection;
        if (sortDir is "" or "asc")
            sqlSortDirection = "ASC";
        else if (sortDir is "desc")
            sqlSortDirection = "DESC";
        else
            return GeneralErrors.ValueIsInvalid(nameof(request.SortDir)).ToErrors();

        bool? isDeleted = request.IsDeleted;

        string? searchPattern = string.IsNullOrWhiteSpace(request.Search)
            ? null
            : $"%{DepartmentSearch.EscapeLike(request.Search.Trim())}%";

        long offset = ((long)page - 1) * pageSize;

        string sql = $"""
            {FilteredDepartmentsCte},
            total AS (
                SELECT count(*) AS total_count
                FROM filtered_departments
            )
            SELECT t.total_count AS "TotalCount",
                   p.id AS "Id",
                   p.name AS "Name",
                   p.path::text AS "Path",
                   p.parentid AS "ParentId",
                   p.updated_at AS "UpdatedAt",
                   p.deleted_at AS "DeletedAt",
                   p.chiefpositionid AS "ChiefPositionId",
                   p.childsids AS "ChildsIds",
                   p.locationsids AS "LocationsIds",
                   p.positionsids AS "PositionsIds"
            FROM total AS t
            LEFT JOIN LATERAL (
                SELECT fd.id,
                       fd.name,
                       fd.path,
                       fd.parentid,
                       fd.updated_at,
                       fd.deleted_at,
                       (
                           SELECT dcp.positionmatrix_id
                           FROM department_chiefpositions dcp
                           WHERE dcp.department_id = fd.id
                           LIMIT 1
                       ) AS chiefpositionid,
                       ARRAY(
                           SELECT c.id
                           FROM departments c
                           WHERE c.parentid = fd.id
                             AND c.deleted_at IS NULL
                           ORDER BY c.name, c.id
                       ) AS childsids,
                       ARRAY(
                           SELECT dl.location_id
                           FROM department_locations dl
                           WHERE dl.department_id = fd.id
                           ORDER BY dl.location_id
                       ) AS locationsids,
                       ARRAY(
                           SELECT dp.position_id
                           FROM department_positions dp
                           WHERE dp.department_id = fd.id
                           ORDER BY dp.position_id
                       ) AS positionsids
                FROM filtered_departments fd
                ORDER BY {sortExpression} {sqlSortDirection}, fd.id ASC
                LIMIT @pageSize OFFSET @offset
            ) AS p ON true;
            """;

        var parameters = new
        {
            searchPattern,
            pageSize,
            offset,
            isDeleted,
            excludedIds = request.ExcludedIds ?? [],
        };

        using IDbConnection connection = await _connectionFactory
            .CreateConnectionAsync(cancellationToken)
            .ConfigureAwait(false);

        List<DepartmentPageRow> rows = (await connection
            .QueryAsync<DepartmentPageRow>(sql, parameters)
            .ConfigureAwait(false))
            .ToList();

        long totalCount = rows.Count > 0 ? rows[0].TotalCount : 0;
        List<GetDepartmentResponse> items = rows
            .Where(row => row.Id.HasValue)
            .Select(row => new GetDepartmentResponse(
                row.Id!.Value,
                row.ChiefPositionId,
                row.Path!,
                row.Name!,
                row.ParentId,
                row.UpdatedAt,
                row.DeletedAt,
                row.ChildsIds?.ToList() ?? [],
                row.LocationsIds?.ToList() ?? [],
                row.PositionsIds?.ToList() ?? []))
            .ToList();

        _logger.LogInformation(
            "Departments page {Page} size {PageSize} returned {Count} of {TotalCount}",
            page,
            pageSize,
            items.Count,
            totalCount);

        return new GetDepartmentsResponse(items, totalCount);
    }

    private sealed class DepartmentPageRow
    {
        public long TotalCount { get; set; }
        public Guid? Id { get; set; }
        public string? Name { get; set; }
        public string? Path { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }
        public Guid? ParentId { get; set; }
        public Guid? ChiefPositionId { get; set; }
        public Guid[]? ChildsIds { get; set; }
        public Guid[]? LocationsIds { get; set; }
        public Guid[]? PositionsIds { get; set; }
    }
}
