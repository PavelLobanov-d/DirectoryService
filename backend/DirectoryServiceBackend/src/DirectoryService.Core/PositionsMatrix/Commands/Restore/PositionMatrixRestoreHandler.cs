using CSharpFunctionalExtensions;
using DirectoryService.Core.Database;
using DirectoryService.Domain.PositionsMatrix;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DirectoryService.Core.PositionsMatrix.Commands.Restore;

public class PositionMatrixRestoreHandler
    : ICommandHandler<bool, PositionMatrixRestoreCommand>
{
    private readonly IDirectoryServiceDbContext _dbContext;
    private readonly IPositionMatrixRepository _positionMatrixRepository;
    private readonly ITransactionManager _transactionManager;
    private readonly ILogger<PositionMatrixRestoreHandler> _logger;
    private readonly IStatisticsService _stats;

    public PositionMatrixRestoreHandler(
        IDirectoryServiceDbContext dbContext,
        IPositionMatrixRepository positionMatrixRepository,
        ITransactionManager transactionManager,
        ILogger<PositionMatrixRestoreHandler> logger,
        IStatisticsService stats)
    {
        _dbContext = dbContext;
        _positionMatrixRepository = positionMatrixRepository;
        _transactionManager = transactionManager;
        _logger = logger;
        _stats = stats;
    }

    public async Task<Result<bool, Errors>> ExecuteAsync(
        PositionMatrixRestoreCommand command,
        CancellationToken cancellationToken = default)
    {
        PositionMatrix? position = await _dbContext.PositionsMatrix
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(
                item => item.Id == new PositionMatrixId(command.PositionMatrixId),
                cancellationToken)
            .ConfigureAwait(false);

        if (position is null)
        {
            _logger.LogInformation(
                "PositionMatrix {PositionMatrixId} not found",
                command.PositionMatrixId);
            return GeneralErrors.NotFound(command.PositionMatrixId, "Position").ToErrors();
        }

        if (!position.IsDeleted)
        {
            return true;
        }

        Result<bool, Error> duplicateResult =
            await _positionMatrixRepository.HasNameSlugAsync(
                position.Name.Value,
                position.Slug.Value,
                position.ParentId?.Value,
                command.PositionMatrixId,
                cancellationToken)
            .ConfigureAwait(false);

        if (duplicateResult.IsFailure)
        {
            _logger.LogError("Error checking duplicate position before restoring");
            return GeneralErrors.Failure("ошибка проверки уникальности должности").ToErrors();
        }

        if (duplicateResult.Value)
        {
            return GeneralErrors.AlreadyExist().ToErrors();
        }

        Result<ITransactionScope, Error> transactionResult =
            await _transactionManager.BeginTransactionAsync(cancellationToken)
                .ConfigureAwait(false);
        if (transactionResult.IsFailure)
        {
            return transactionResult.Error.ToErrors();
        }

        await using ITransactionScope transaction = transactionResult.Value;

        position.Restore();
        await _stats.CreateAsync(
            command.PositionMatrixId,
            typeof(PositionMatrix).Name,
            Statistica.Level.INFO,
            Statistica.Action.UPDATE,
            "Восстановление",
            cancellationToken).ConfigureAwait(false);

        var saveResult = await _transactionManager.SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);
        if (saveResult.IsFailure)
        {
            var rollbackResult = await transaction.RollBackAsync(cancellationToken)
                .ConfigureAwait(false);
            if (rollbackResult.IsFailure)
            {
                return rollbackResult.Error.ToErrors();
            }

            return saveResult.Error.ToErrors();
        }

        var commitResult = await transaction.CommitAsync(cancellationToken)
            .ConfigureAwait(false);
        if (commitResult.IsFailure)
        {
            return commitResult.Error.ToErrors();
        }

        _logger.LogInformation(
            "Restored PositionMatrix {PositionMatrixId}",
            command.PositionMatrixId);
        return true;
    }
}
