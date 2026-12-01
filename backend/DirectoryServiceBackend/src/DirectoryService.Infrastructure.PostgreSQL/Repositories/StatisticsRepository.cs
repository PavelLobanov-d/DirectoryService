using CSharpFunctionalExtensions;
using Dapper;
using DirectoryService.Core.Database;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace DirectoryService.Infrastructure.PostgreSQL.Repositories;

internal class StatisticsRepository : IStatisticsRepository
{
    private readonly IDirectoryServiceDbContext _dbContex;
    public StatisticsRepository(IDirectoryServiceDbContext dbContex)
    {
        _dbContex = dbContex;
    }
    public async Task<Result<Guid, Errors>> AddAsync(Statistica statistica, CancellationToken cancellationToken = default)
    {
        var result = await _dbContex.Statistics.AddAsync(statistica, cancellationToken).ConfigureAwait(false);
        return result.Entity.Id;
    }

    public async Task<Result<Guid, Error>> AddAsync(
        Statistica statistica,
        IDbConnection connection,
        IDbTransaction? transaction,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO statistics (
                "Id",
                "objectId",
                "objectTypeName",
                "userName",
                "level",
                "action",
                "description",
                "dateTime",
                "parentId",
                "parentTypeName")
            VALUES (
                @Id,
                @objectId,
                @objectTypeName,
                @userName,
                @level,
                @action,
                @description,
                @dateTime,
                @parentId,
                @parentTypeName);
            """;

        await connection
            .ExecuteAsync(new CommandDefinition(
                sql,
                new
                {
                    statistica.Id,
                    statistica.objectId,
                    statistica.objectTypeName,
                    statistica.userName,
                    level = (int)statistica.level,
                    action = (int)statistica.action,
                    statistica.description,
                    dateTime = DateTime.UtcNow,
                    statistica.parentId,
                    statistica.parentTypeName,
                },
                transaction,
                cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        return statistica.Id;
    }
    public async Task<Result<List<Statistica>, Error>> GetByObjectIdAsync(Guid objectId, CancellationToken cancellationToken = default)
    {
        List<Statistica> rows = await _dbContex.Statistics
            .AsNoTracking()
            .Where(item => item.objectId == objectId)
            .OrderByDescending(item => item.dateTime)
            .ThenByDescending(item => item.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows;
    }

    public async Task<Result<List<Statistica>, Error>> GetByParentIdAsync(Guid parentId, CancellationToken cancellationToken = default)
    {
        List<Statistica> rows = await _dbContex.Statistics
            .AsNoTracking()
            .Where(item => item.parentId == parentId)
            .OrderByDescending(item => item.dateTime)
            .ThenByDescending(item => item.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows;
    }
}
