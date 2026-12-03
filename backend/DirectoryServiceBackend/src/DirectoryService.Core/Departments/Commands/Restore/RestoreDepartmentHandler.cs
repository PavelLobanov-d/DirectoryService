using CSharpFunctionalExtensions;
using DirectoryService.Core.Database;
using DirectoryService.Domain.Departments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DirectoryService.Core.Departments.Commands.Restore;

public class RestoreDepartmentHandler
    : ICommandHandler<bool, RestoreDepartmentCommand>
{
    private readonly IDirectoryServiceDbContext _dbContext;
    private readonly IDepartmentsRepository _departmentRepository;
    private readonly ITransactionManager _transactionManager;
    private readonly ILogger<RestoreDepartmentHandler> _logger;
    private readonly IStatisticsService _stats;

    public RestoreDepartmentHandler(
        IDirectoryServiceDbContext dbContext,
        IDepartmentsRepository departmentRepository,
        ITransactionManager transactionManager,
        ILogger<RestoreDepartmentHandler> logger,
        IStatisticsService stats)
    {
        _dbContext = dbContext;
        _departmentRepository = departmentRepository;
        _transactionManager = transactionManager;
        _logger = logger;
        _stats = stats;
    }

    public async Task<Result<bool, Errors>> ExecuteAsync(
        RestoreDepartmentCommand command,
        CancellationToken cancellationToken = default)
    {
        Department? department = await _dbContext.Departments
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(
                item => item.Id == new DepartmentId(command.DepartmentId),
                cancellationToken)
            .ConfigureAwait(false);

        if (department is null)
        {
            _logger.LogInformation(
                "Department {DepartmentId} not found",
                command.DepartmentId);
            return GeneralErrors.NotFound(command.DepartmentId, "Department").ToErrors();
        }

        if (!department.IsDeleted)
        {
            return true;
        }

        var duplicateResult = await _departmentRepository
            .HasNameSlugAsync(
                department.Name.Value,
                department.Slug.Value,
                department.ParentId?.Value,
                command.DepartmentId,
                cancellationToken)
            .ConfigureAwait(false);
        if (duplicateResult.IsFailure)
        {
            _logger.LogError("Error checking duplicate department before restoring");
            return GeneralErrors.Failure(
                "ошибка проверки уникальности департамента").ToErrors();
        }

        if (duplicateResult.Value)
        {
            return GeneralErrors.AlreadyExist().ToErrors();
        }

        var transactionResult = await _transactionManager
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);
        if (transactionResult.IsFailure)
        {
            return transactionResult.Error.ToErrors();
        }

        await using ITransactionScope transaction = transactionResult.Value;

        department.Restore();
        await _stats.CreateAsync(
            command.DepartmentId,
            typeof(Department).Name,
            Statistica.Level.INFO,
            Statistica.Action.UPDATE,
            "Восстановление",
            cancellationToken).ConfigureAwait(false);

        var saveResult = await _transactionManager
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);
        if (saveResult.IsFailure)
        {
            var rollbackResult = await transaction
                .RollBackAsync(cancellationToken)
                .ConfigureAwait(false);
            if (rollbackResult.IsFailure)
            {
                return rollbackResult.Error.ToErrors();
            }

            return saveResult.Error.ToErrors();
        }

        var commitResult = await transaction
            .CommitAsync(cancellationToken)
            .ConfigureAwait(false);
        if (commitResult.IsFailure)
        {
            return commitResult.Error.ToErrors();
        }

        _logger.LogInformation(
            "Restored department {DepartmentId}",
            command.DepartmentId);
        return true;
    }
}
