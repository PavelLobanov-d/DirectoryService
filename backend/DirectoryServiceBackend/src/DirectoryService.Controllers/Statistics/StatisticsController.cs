using CSharpFunctionalExtensions;
using DirectoryService.Contracts.Statistics;
using Microsoft.AspNetCore.Mvc;
using Shared.Framework.Statistics;
using Shared.Kernel.Statistics;

namespace DirectoryService.Controllers.Statistics;

[ApiController]
[Route("statistics")]
public class StatisticsController : ControllerBase
{
    [HttpGet("by-object/{objectId:guid}")]
    [ProducesResponseType<Envelope<List<StatisticaResponse>>>(200)]
    [ProducesResponseType<Envelope>(400)]
    [ProducesResponseType<Envelope>(500)]
    public async Task<EndPointResult<List<StatisticaResponse>>> GetByObjectIdAsync(
        [FromServices] IStatisticsService statisticsService,
        [FromRoute] Guid objectId,
        [FromQuery] int? level,
        CancellationToken cancellationToken)
    {
        Result<List<Statistica>, Error> result = await statisticsService
            .GetByObjectIdAsync(objectId, cancellationToken)
            .ConfigureAwait(false);

        if (result.IsFailure)
            return Result.Failure<List<StatisticaResponse>, Errors>(result.Error.ToErrors());

        return ToResponses(result.Value, level);
    }

    [HttpGet("by-parent/{parentId:guid}")]
    [ProducesResponseType<Envelope<List<StatisticaResponse>>>(200)]
    [ProducesResponseType<Envelope>(400)]
    [ProducesResponseType<Envelope>(500)]
    public async Task<EndPointResult<List<StatisticaResponse>>> GetByParentIdAsync(
        [FromServices] IStatisticsService statisticsService,
        [FromRoute] Guid parentId,
        [FromQuery] int? level,
        CancellationToken cancellationToken)
    {
        Result<List<Statistica>, Error> result = await statisticsService
            .GetByParentIdAsync(parentId, cancellationToken)
            .ConfigureAwait(false);

        if (result.IsFailure)
            return Result.Failure<List<StatisticaResponse>, Errors>(result.Error.ToErrors());

        return ToResponses(result.Value, level);
    }

    private static Result<List<StatisticaResponse>, Errors> ToResponses(
        List<Statistica> items,
        int? level)
    {
        List<StatisticaResponse> responses = items
            .Where(item => level is null || (int)item.level == level.Value)
            .Select(item => new StatisticaResponse(
                item.Id,
                item.objectId,
                item.objectTypeName,
                item.userName,
                (int)item.level,
                (int)item.action,
                item.description,
                item.dateTime,
                item.parentId,
                item.parentTypeName))
            .ToList();

        return Result.Success<List<StatisticaResponse>, Errors>(responses);
    }
}
