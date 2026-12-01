using System.Data;
using CSharpFunctionalExtensions;
using Dapper;
using DirectoryService.Contracts.Locations;
using DirectoryService.Core.Database;
using Microsoft.Extensions.Logging;

namespace DirectoryService.Core.Locations.Queries.GetById;

public class LocationGetByIdHandler : ICommandHandler<GetLocationResponse, LocationGetByIdCommand>
{
    private const string Sql = """
        SELECT l.id,
               l.name,
               l.address,
               l.created_at AS "CreatedAt",
               l.deleted_at AS "DeletedAt",
               ARRAY(
                   SELECT dl.department_id
                   FROM department_locations dl
                   WHERE dl.location_id = l.id
                   ORDER BY dl.department_id
               ) AS departmentids
        FROM locations l
        WHERE l.id = @locationId
          AND (l.deleted_at IS NOT NULL) = COALESCE(@isDeleted, FALSE);
        """;

    private readonly IDbConnectionFactory _connectionFactory;
    private readonly ILogger<LocationGetByIdHandler> _logger;

    public LocationGetByIdHandler(
        IDbConnectionFactory connectionFactory,
        ILogger<LocationGetByIdHandler> logger)
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    public async Task<Result<GetLocationResponse, Errors>> ExecuteAsync(
        LocationGetByIdCommand command,
        CancellationToken cancellationToken)
    {
        using IDbConnection connection = await _connectionFactory
            .CreateConnectionAsync(cancellationToken)
            .ConfigureAwait(false);

        LocationRow? row = await connection
            .QuerySingleOrDefaultAsync<LocationRow>(new CommandDefinition(
                Sql,
                new
                {
                    locationId = command.LocationId,
                    isDeleted = command.IsDeleted,
                },
                cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        if (row is null)
        {
            _logger.LogInformation("Location {LocationId} not found", command.LocationId);
            return GeneralErrors.NotFound(command.LocationId, "Location").ToErrors();
        }

        return new GetLocationResponse(
            row.Id,
            row.Name,
            row.Address,
            row.CreatedAt,
            row.DeletedAt,
            row.DepartmentIds?.ToList() ?? []);
    }

    private sealed class LocationRow
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = null!;
        public string Address { get; set; } = null!;
        public DateTime CreatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }
        public Guid[]? DepartmentIds { get; set; }
    }
}
