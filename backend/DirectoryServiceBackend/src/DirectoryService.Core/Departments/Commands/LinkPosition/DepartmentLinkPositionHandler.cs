using CSharpFunctionalExtensions;
using DirectoryService.Core.Database;
using DirectoryService.Core.DepartmentChiefPositions;
using DirectoryService.Core.DepartmentPositions;
using DirectoryService.Core.PositionsMatrix;
using DirectoryService.Domain.DepartmentChiefPositions;
using DirectoryService.Domain.DepartmentPositions;
using DirectoryService.Domain.Departments;
using DirectoryService.Domain.PositionsMatrix;
using DirectoryService.Domain.shared;
using Microsoft.Extensions.Logging;

namespace DirectoryService.Core.Departments.Commands.LinkPosition;

public class DepartmentLinkPositionHandler : ICommandHandler<CreatedObjectGuid, DepartmentLinkPositionCommand>
{
    private readonly IDepartmentsRepository _departmentRepository;
    private readonly IPositionMatrixService _positionMatrixService;
    private readonly IDepartmentsChiefPositionRepository _departmentChiefPositionsRepository;
    private readonly IDepartmentPositionsRepository _departmentPositionsRepository;
    private readonly ITransactionManager _transactionManager;
    private readonly ILogger<DepartmentLinkPositionHandler> _logger;
    private readonly IStatisticsService _stats;

    public DepartmentLinkPositionHandler(
        IDepartmentsRepository departmentRepository,
        IPositionMatrixService positionMatrixService,
        IDepartmentsChiefPositionRepository departmentChiefPositionsRepository,
        IDepartmentPositionsRepository departmentPositionsRepository,
        ITransactionManager transactionManager,
        ILogger<DepartmentLinkPositionHandler> logger,
        IStatisticsService stats)
    {
        _departmentChiefPositionsRepository = departmentChiefPositionsRepository;
        _departmentPositionsRepository = departmentPositionsRepository;
        _departmentRepository = departmentRepository;
        _positionMatrixService = positionMatrixService;
        _transactionManager = transactionManager;
        _logger = logger;
        _stats = stats;
    }
    public async Task<Result<CreatedObjectGuid, Errors>> ExecuteAsync(
        DepartmentLinkPositionCommand command,
        CancellationToken cancellationToken = default)
    {
        //поиск департамента
        var resultDepartment = await _departmentRepository.GetByIdAsync(command.DepartmentId, cancellationToken).ConfigureAwait(false);
        if (resultDepartment.IsFailure)
        {
            _logger.LogError("Error _departmentRepository.GetByIdAsync");
            return GeneralErrors.Failure("ошибка запроса поиска департамента").ToErrors();
        }
        if (resultDepartment.Value == null)
        {
            return GeneralErrors.NotFound(command.DepartmentId, "Department").ToErrors();
        }
        Department department = resultDepartment.Value;

        //поиск присоединяемой должности
        var resultPositionMatrix = await _positionMatrixService.GetByIdAsync(command.PositionMatrixId, cancellationToken).ConfigureAwait(false);
        if (resultPositionMatrix.IsFailure)
            return resultPositionMatrix.Error.ToErrors();

        if (resultPositionMatrix.Value == null)
        {
            return GeneralErrors.NotFound(command.PositionMatrixId, "PositionMatrix").ToErrors();
        }
        PositionMatrix positionMatrix = resultPositionMatrix.Value;

        //проверка на существование связи
        var resultLink = await _departmentPositionsRepository
            .GetByDepartmentAndPositionAsync(command.DepartmentId, command.PositionMatrixId, cancellationToken)
            .ConfigureAwait(false);
        if (resultLink.IsFailure)
        {
            _logger.LogError("Error _departmentPositionsRepository.GetByDepartmentAndPositionAsync");
            return GeneralErrors.Failure("ошибка запроса поиска связи подразделение-должность").ToErrors();
        }
        if (resultLink.Value != null)
        {
            _logger.LogError(
                "Department {DepartmentId} is already linked to PositionMatrix {PositionMatrixId}",
                command.DepartmentId,
                command.PositionMatrixId);
            return Error.Conflict("record.already.exist", "должность уже привязана к подразделению").ToErrors();
        }

        //поиск должности начальника
        var resultChiefDepartament = await _departmentChiefPositionsRepository.GetByDepartmentIdAsync(
            department.Id.Value,
            cancellationToken).ConfigureAwait(false);
        if (resultChiefDepartament.IsFailure)
        {
            _logger.LogError("Error _departmentChiefPositionsRepository.GetByDepartmentIdAsync");
            return GeneralErrors.Failure("ошибка поиска должности начальника департамента").ToErrors();
        }
        if (resultChiefDepartament.Value == null)
        {
            _logger.LogError("Record of DepartmentChiefPositionMatrix not found {DepartmentId}", department.Id);
            return GeneralErrors.NotFound(department.Id.Value, "DepartmentChiefPosition").ToErrors();
        }
        DepartmentChiefPosition departamentChief = resultChiefDepartament.Value;

        //проверка на подчинённость должности начальника
        if (positionMatrix.ParentId == null)
            return GeneralErrors.ValueIsInvalid("нельзя прикрепить должность высшего уровня").ToErrors();

        var resultChild = await _positionMatrixService.FindChildByIdAsync(departamentChief.PositionMatrix, positionMatrix.Id, cancellationToken).ConfigureAwait(false);
        if (resultChild.IsFailure)
            return resultChild.Error.ToErrors();
        if (resultChild.Value == null)
            return GeneralErrors.ValueIsInvalid("прикрепляемая должность должна быть зависима от должности начальника департамента").ToErrors();

        var transactionScopeResult = await _transactionManager.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        if (transactionScopeResult.IsFailure)
            return transactionScopeResult.Error.ToErrors();

        await using var transactionScope = transactionScopeResult.Value;

        DepartmentPosition link;
        try
        {
            link = department.LinkPosition(positionMatrix);
        }
        catch (DSException ex)
        {
            var rollbackResult = await transactionScope.RollBackAsync(cancellationToken).ConfigureAwait(false);
            if (rollbackResult.IsFailure)
                return rollbackResult.Error.ToErrors();

            return GeneralErrors.OtherError(ex.Message).ToErrors();
        }

        await _stats.CreateAsync(
            positionMatrix.Id.Value,
            positionMatrix.GetType().Name,
            Statistica.Level.INFO,
            Statistica.Action.ATTACH,
            $"Присоединена должность {positionMatrix.Name.Value}",
            department.Id.Value,
            typeof(Department).Name,
            cancellationToken).ConfigureAwait(false);

        await _stats.CreateAsync(
            department.Id.Value,
            typeof(Department).Name,
            Statistica.Level.INFO,
            Statistica.Action.ATTACH,
            $"Присоединена должность {positionMatrix.Name.Value}",
            positionMatrix.Id.Value,
            positionMatrix.GetType().Name,
            cancellationToken).ConfigureAwait(false);

        var saveResult = await _transactionManager.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        if (saveResult.IsFailure)
        {
            var rollbackResult = await transactionScope.RollBackAsync(cancellationToken).ConfigureAwait(false);
            if (rollbackResult.IsFailure)
                return rollbackResult.Error.ToErrors();

            return saveResult.Error.ToErrors();
        }

        var commitResult = await transactionScope.CommitAsync(cancellationToken).ConfigureAwait(false);
        if (commitResult.IsFailure)
            return commitResult.Error.ToErrors();

        return new CreatedObjectGuid(link.Id.Value);
    }
}
