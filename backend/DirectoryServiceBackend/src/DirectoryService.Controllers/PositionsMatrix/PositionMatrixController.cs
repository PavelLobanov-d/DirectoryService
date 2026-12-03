using DirectoryService.Contracts;
using DirectoryService.Contracts.PositionsMatrix;
using DirectoryService.Core.PositionsMatrix;
using DirectoryService.Core.PositionsMatrix.Commands.ChangeParent;
using DirectoryService.Core.PositionsMatrix.Commands.Create;
using DirectoryService.Core.PositionsMatrix.Commands.Delete;
using DirectoryService.Core.PositionsMatrix.Commands.Rename;
using DirectoryService.Core.PositionsMatrix.Commands.Restore;
using DirectoryService.Core.PositionsMatrix.Commands.Update;
using DirectoryService.Core.PositionsMatrix.Queries.Get;
using DirectoryService.Core.PositionsMatrix.Queries.GetById;
using DirectoryService.Core.PositionsMatrix.Queries.GetByParentId;
using DirectoryService.Core.PositionsMatrix.Queries.Search;
using Microsoft.AspNetCore.Mvc;

namespace DirectoryService.Controllers.PositionsMatrix;


[ApiController]
[Route("positions")]
public class PositionMatrixController : ControllerBase
{
    private readonly IPositionMatrixService _positionMatrixService;
    public PositionMatrixController(IPositionMatrixService positionMatrixService)
    {
        _positionMatrixService = positionMatrixService;
    }

    [HttpPost]
    [ProducesResponseType<Envelope<CreatedObjectGuid>>(201)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(404)]
    [ProducesResponseType<Envelope>(409)]
    public async Task<EndPointResult<CreatedObjectGuid>> CreateAsync(
        [FromServices] ICommandHandler<CreatedObjectGuid, PositionMatrixCreateCommand> handler,
        [FromBody] CreatePositionMatrixDto request,
        CancellationToken cancellationToken)
    {
        var command = new PositionMatrixCreateCommand(request);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpGet]
    [ProducesResponseType<Envelope<PagedResult<GetPositionMatrixResponse>>>(200)]
    [ProducesResponseType<Envelope>(400)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(404)]
    public async Task<EndPointResult<PagedResult<GetPositionMatrixResponse>>> GetAsync(
        [FromServices] ICommandHandler<PagedResult<GetPositionMatrixResponse>, PositionMatrixGetCommand> handler,
        [FromQuery] GetPositionsMatrixRequest request,
        CancellationToken cancellationToken)
    {
        var command = new PositionMatrixGetCommand(request);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpGet("{positionMatrixId:guid}")]
    [ProducesResponseType<Envelope<GetPositionMatrixResponse>>(200)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(404)]
    public async Task<EndPointResult<GetPositionMatrixResponse>> GetByIdAsync(
        [FromServices] ICommandHandler<GetPositionMatrixResponse, PositionMatrixGetByIdCommand> handler,
        [FromRoute] Guid positionMatrixId,
        CancellationToken cancellationToken)
    {
        var command = new PositionMatrixGetByIdCommand(positionMatrixId);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpGet("{positionMatrixId:guid}/children")]
    [ProducesResponseType<Envelope<List<GetPositionMatrixResponse>>>(200)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(404)]
    public async Task<EndPointResult<List<GetPositionMatrixResponse>>> GetChildrenAsync(
        [FromServices] ICommandHandler<List<GetPositionMatrixResponse>, PositionMatrixGetByParentIdCommand> handler,
        [FromRoute] Guid positionMatrixId,
        [FromQuery] bool? includeDeleted,
        CancellationToken cancellationToken)
    {
        var command = new PositionMatrixGetByParentIdCommand(positionMatrixId, includeDeleted);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpGet("search")]
    [ProducesResponseType<Envelope<List<PositionMatrixTreeSearchItemResponse>>>(200)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(400)]
    public async Task<EndPointResult<List<PositionMatrixTreeSearchItemResponse>>> SearchAsync(
        [FromServices] ICommandHandler<List<PositionMatrixTreeSearchItemResponse>, PositionMatrixSearchCommand> handler,
        [FromQuery] string? q,
        [FromQuery] bool? isDeleted,
        CancellationToken cancellationToken)
    {
        var command = new PositionMatrixSearchCommand(q ?? string.Empty, isDeleted);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpPatch("{positionMatrixId:guid}")]
    [ProducesResponseType<Envelope<bool>>(200)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(400)]
    [ProducesResponseType<Envelope>(404)]
    [ProducesResponseType<Envelope>(409)]
    public async Task<EndPointResult<bool>> RenameAsync(
        [FromServices] ICommandHandler<bool, RenamePositionCommand> handler,
        [FromRoute] Guid positionMatrixId,
        [FromBody] RenamePositionDto request,
        CancellationToken cancellationToken)
    {
        var command = new RenamePositionCommand(positionMatrixId, request);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpPut("{positionMatrixId:guid}")]
    [ProducesResponseType<Envelope<bool>>(200)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(404)]
    [ProducesResponseType<Envelope>(409)]
    public async Task<EndPointResult<bool>> UpdateAsync(
        [FromServices] ICommandHandler<bool, PositionMatrixUpdateCommand> handler,
        [FromRoute] Guid positionMatrixId,
        [FromBody] UpdatePositionMatrixDto request,
        CancellationToken cancellationToken)
    {
        var command = new PositionMatrixUpdateCommand(positionMatrixId, request);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpPut("move/{positionMatrixId:guid}")]
    [ProducesResponseType<Envelope<bool>>(200)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(404)]
    [ProducesResponseType<Envelope>(409)]
    public async Task<EndPointResult<bool>> Move(
        [FromServices] ICommandHandler<bool, PositionMatrixChangeParentCommand> handler,
        [FromRoute] Guid positionMatrixId,
        [FromBody] Guid newParentId,
        CancellationToken cancellationToken)
    {
        var command = new PositionMatrixChangeParentCommand(positionMatrixId, newParentId);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpPut("{positionMatrixId:guid}/parent")]
    [ProducesResponseType<Envelope<ChangePositionMatrixParentResponse>>(200)]
    [ProducesResponseType<Envelope>(400)]
    [ProducesResponseType<Envelope>(404)]
    [ProducesResponseType<Envelope>(409)]
    [ProducesResponseType<Envelope>(500)]
    public async Task<EndPointResult<ChangePositionMatrixParentResponse>> ChangeParentAsync(
        [FromServices] ICommandHandler<ChangePositionMatrixParentResponse, ChangePositionMatrixParentCommand> handler,
        [FromRoute] Guid positionMatrixId,
        [FromBody] ChangePositionMatrixParentDto? request,
        CancellationToken cancellationToken)
    {
        var command = new ChangePositionMatrixParentCommand(positionMatrixId, request?.ParentId);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpDelete("{positionMatrixId:guid}")]
    [ProducesResponseType<Envelope<bool>>(200)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(404)]
    public async Task<EndPointResult<bool>> Delete(
        [FromServices] ICommandHandler<bool, PositionMatrixDeleteCommand> handler,
        [FromRoute] Guid positionMatrixId,
        CancellationToken cancellationToken)
    {
        var command = new PositionMatrixDeleteCommand(positionMatrixId);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpPost("{positionMatrixId:guid}/restore")]
    [ProducesResponseType<Envelope<bool>>(200)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(404)]
    [ProducesResponseType<Envelope>(409)]
    public async Task<EndPointResult<bool>> RestoreAsync(
        [FromServices] ICommandHandler<bool, PositionMatrixRestoreCommand> handler,
        [FromRoute] Guid positionMatrixId,
        CancellationToken cancellationToken)
    {
        var command = new PositionMatrixRestoreCommand(positionMatrixId);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }
}
