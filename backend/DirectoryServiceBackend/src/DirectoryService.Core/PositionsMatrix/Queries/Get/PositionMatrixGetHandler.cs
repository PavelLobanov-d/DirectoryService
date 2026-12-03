using System.Data;
using CSharpFunctionalExtensions;
using Dapper;
using DirectoryService.Contracts;
using DirectoryService.Contracts.PositionsMatrix;
using DirectoryService.Core.Database;
using Microsoft.Extensions.Logging;

namespace DirectoryService.Core.PositionsMatrix.Queries.Get;

public class PositionMatrixGetHandler
    : ICommandHandler<PagedResult<GetPositionMatrixResponse>, PositionMatrixGetCommand>
{
    private const int DEFAULT_PAGE_SIZE = 20;
    private const int MAX_PAGE_SIZE = 100;

    private static readonly IReadOnlyDictionary<string, string> SortExpressions =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["name"] = "lower(fp.name)",
            ["slug"] = "lower(fp.slug)",
            ["path"] = "fp.path::text",
            ["updatedat"] = "fp.updated_at",
            ["updated_at"] = "fp.updated_at",
            ["deletedat"] = "fp.deleted_at",
            ["deleted_at"] = "fp.deleted_at",
        };

    private const string FilteredPositionsCte = """
        WITH excluded_paths AS (
            SELECT ex.path
            FROM positionsmatrix AS ex
            WHERE ex.id = ANY(@excludedIds)
        ),
        filtered_positions AS (
            SELECT fp.id,
                   fp.name,
                   fp.slug,
                   fp.path,
                   fp.parentid,
                   fp.updated_at,
                   fp.deleted_at
            FROM positionsmatrix AS fp
            WHERE ((@isDeleted IS NULL AND fp.deleted_at IS NULL) OR (fp.deleted_at IS NOT NULL) = @isDeleted)
              AND NOT EXISTS (
                  SELECT 1
                  FROM excluded_paths ep
                  WHERE fp.path <@ ep.path
              )
              AND (
                  @searchPattern IS NULL
                  OR fp.name ILIKE @searchPattern ESCAPE '\'
                  OR fp.slug ILIKE @searchPattern ESCAPE '\'
                  OR fp.path::text ILIKE @searchPattern ESCAPE '\'
              )
        )
        """;

    private readonly IDbConnectionFactory _connectionFactory;
    private readonly ILogger<PositionMatrixGetHandler> _logger;

    public PositionMatrixGetHandler(
        IDbConnectionFactory connectionFactory,
        ILogger<PositionMatrixGetHandler> logger)
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    public async Task<Result<PagedResult<GetPositionMatrixResponse>, Errors>> ExecuteAsync(
        PositionMatrixGetCommand command,
        CancellationToken cancellationToken = default)
    {
        GetPositionsMatrixRequest request = command.Request;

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
            : $"%{PositionMatrixSearch.EscapeLike(request.Search.Trim())}%";

        long offset = ((long)page - 1) * pageSize;

        string sql = $"""
            {FilteredPositionsCte},
            total AS (
                SELECT count(*) AS total_count
                FROM filtered_positions
            )
            SELECT t.total_count AS "TotalCount",
                   p.id AS "Id",
                   p.name AS "Name",
                   p.path::text AS "Path",
                   p.parentid AS "ParentId",
                   p.childsids AS "ChildsIds"
            FROM total AS t
            LEFT JOIN LATERAL (
                SELECT fp.id,
                       fp.name,
                       fp.path,
                       fp.parentid,
                       ARRAY(
                           SELECT c.id
                           FROM positionsmatrix c
                           WHERE c.parentid = fp.id
                             AND c.deleted_at IS NULL
                           ORDER BY c.name, c.id
                       ) AS childsids
                FROM filtered_positions fp
                ORDER BY {sortExpression} {sqlSortDirection}, fp.id ASC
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

        List<PositionMatrixPageRow> rows = (await connection
            .QueryAsync<PositionMatrixPageRow>(sql, parameters)
            .ConfigureAwait(false))
            .ToList();

        long totalCount = rows.Count > 0 ? rows[0].TotalCount : 0;
        List<GetPositionMatrixResponse> items = rows
            .Where(row => row.Id.HasValue)
            .Select(row => new GetPositionMatrixResponse(
                row.Id!.Value,
                row.Name!,
                row.Path!,
                row.ParentId,
                row.DeletedAt,
                row.UpdatedAt,
                row.ChildsIds?.ToList() ?? []))
            .ToList();

        _logger.LogInformation(
            "Positions page {Page} size {PageSize} returned {Count} of {TotalCount}",
            page,
            pageSize,
            items.Count,
            totalCount);

        return new PagedResult<GetPositionMatrixResponse>(items, totalCount, page, pageSize);
    }

    private sealed class PositionMatrixPageRow
    {
        public long TotalCount { get; set; }
        public Guid? Id { get; set; }
        public string? Name { get; set; }
        public string? Path { get; set; }
        public Guid? ParentId { get; set; }
        public DateTime? DeletedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public Guid[]? ChildsIds { get; set; }
    }
}
