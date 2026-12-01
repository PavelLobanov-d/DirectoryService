using CSharpFunctionalExtensions;
using DirectoryService.Core.Database;
using DirectoryService.Core.Locations;
using DirectoryService.Domain.Locations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DirectoryService.Core.Locations.Commands.Restore;

public class LocationRestoreHandler : ICommandHandler<bool, LocationRestoreCommand>
{
    private readonly IDirectoryServiceDbContext _dbContext;
    private readonly ILocationsRepository _locationsRepository;
    private readonly ITransactionManager _transactionManager;
    private readonly ILogger<LocationRestoreHandler> _logger;
    private readonly IStatisticsService _stats;

    public LocationRestoreHandler(
        IDirectoryServiceDbContext dbContext,
        ILocationsRepository locationsRepository,
        ITransactionManager transactionManager,
        ILogger<LocationRestoreHandler> logger,
        IStatisticsService stats)
    {
        _dbContext = dbContext;
        _locationsRepository = locationsRepository;
        _transactionManager = transactionManager;
        _logger = logger;
        _stats = stats;
    }

    public async Task<Result<bool, Errors>> ExecuteAsync(
        LocationRestoreCommand command,
        CancellationToken cancellationToken)
    {
        var location = await _dbContext.Locations
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(
                item => item.Id == new LocationId(command.LocationId),
                cancellationToken)
            .ConfigureAwait(false);

        if (location is null)
        {
            _logger.LogInformation("Location {LocationId} not found", command.LocationId);
            return GeneralErrors.NotFound(command.LocationId, "Location").ToErrors();
        }

        if (!location.IsDeleted)
        {
            return true;
        }

        var duplicateNameResult = await _locationsRepository
            .HasNameAsync(location.Name.Value, command.LocationId, cancellationToken)
            .ConfigureAwait(false);
        if (duplicateNameResult.IsFailure)
        {
            _logger.LogError("Error checking active location name before restoring");
            return GeneralErrors.Failure("ошибка проверки имени локации").ToErrors();
        }
        if (duplicateNameResult.Value)
        {
            return GeneralErrors.AlreadyExist().ToErrors();
        }

        return await RestoreAsync(location, command.LocationId, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<Result<bool, Errors>> RestoreAsync(
        Location location,
        Guid locationId,
        CancellationToken cancellationToken)
    {
        var transactionScopeResult = await _transactionManager
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);
        if (transactionScopeResult.IsFailure)
        {
            return transactionScopeResult.Error.ToErrors();
        }

        var transactionScope = transactionScopeResult.Value;
        await using var transactionScopeDisposer = transactionScope.ConfigureAwait(false);

        location.Restore();
        await _stats.CreateAsync(
            locationId,
            typeof(Location).Name,
            Statistica.Level.INFO,
            Statistica.Action.UPDATE,
            "Восстановление",
            cancellationToken).ConfigureAwait(false);

        var saveResult = await _transactionManager
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);
        if (saveResult.IsFailure)
        {
            var rollbackResult = await transactionScope
                .RollBackAsync(cancellationToken)
                .ConfigureAwait(false);
            if (rollbackResult.IsFailure)
            {
                return rollbackResult.Error.ToErrors();
            }

            return saveResult.Error.ToErrors();
        }

        var commitResult = await transactionScope
            .CommitAsync(cancellationToken)
            .ConfigureAwait(false);
        if (commitResult.IsFailure)
        {
            return commitResult.Error.ToErrors();
        }

        _logger.LogInformation("Restored location {LocationId}", locationId);
        return true;
    }
}
