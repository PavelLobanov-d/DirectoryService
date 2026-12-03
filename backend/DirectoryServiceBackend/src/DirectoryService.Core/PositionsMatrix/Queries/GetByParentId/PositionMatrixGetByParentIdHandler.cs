using System.Data;
using CSharpFunctionalExtensions;
using Dapper;
using DirectoryService.Contracts.PositionsMatrix;
using DirectoryService.Core.Database;
using Microsoft.Extensions.Logging;

namespace DirectoryService.Core.PositionsMatrix.Queries.GetByParentId;

public class PositionMatrixGetByParentIdHandler
    : ICommandHandler<List<GetPositionMatrixResponse>, PositionMatrixGetByParentIdCommand>
{
    private readonly IDbConnectionFactory _connectionFactory;
    private readonly ILogger<PositionMatrixGetByParentIdHandler> _logger;

    public PositionMatrixGetByParentIdHandler(
        IDbConnectionFactory connectionFactory,
        ILogger<PositionMatrixGetByParentIdHandler> logger)
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    public async Task<Result<List<GetPositionMatrixResponse>, Errors>> ExecuteAsync(
        PositionMatrixGetByParentIdCommand command,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM positionsmatrix parent
                WHERE parent.id = @parentId
            );

            SELECT
                child.id,
                child.name,
                child.path::text AS path,
                child.parentid,
                child.deleted_at AS deletedat,
                child.updated_at AS updatedat,
                ARRAY(
                    SELECT grandchild.id
                    FROM positionsmatrix grandchild
                    WHERE grandchild.parentid = child.id
                      AND (@includeDeleted IS TRUE OR grandchild.deleted_at IS NULL)
                    ORDER BY grandchild.name, grandchild.id
                ) AS childsids
            FROM positionsmatrix child
            WHERE (@includeDeleted IS TRUE OR child.deleted_at IS NULL)
              AND child.parentid = @parentId
            ORDER BY child.name, child.id;
            """;

        using IDbConnection connection = await _connectionFactory
            .CreateConnectionAsync(cancellationToken)
            .ConfigureAwait(false);

        using SqlMapper.GridReader grid = await connection
            .QueryMultipleAsync(new CommandDefinition(
                sql,
                new { parentId = command.ParentPositionMatrixId, includeDeleted = command.IncludeDeleted },
                cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        bool parentExists = await grid.ReadSingleAsync<bool>().ConfigureAwait(false);
        if (!parentExists)
        {
            _logger.LogInformation(
                "PositionMatrix {PositionMatrixId} not found",
                command.ParentPositionMatrixId);
            return GeneralErrors.NotFound(command.ParentPositionMatrixId, "Position").ToErrors();
        }

        IEnumerable<PositionMatrixChildRow> rows = await grid
            .ReadAsync<PositionMatrixChildRow>()
            .ConfigureAwait(false);

        return rows
            .Select(row => new GetPositionMatrixResponse(
                row.Id,
                row.Name,
                row.Path,
                row.ParentId,
                row.DeletedAt,
                row.UpdatedAt,
                row.ChildsIds.ToList()))
            .ToList();
    }

    private sealed class PositionMatrixChildRow
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = null!;
        public string Path { get; set; } = null!;
        public Guid? ParentId { get; set; }
        public DateTime? DeletedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public Guid[] ChildsIds { get; set; } = [];
    }
}
