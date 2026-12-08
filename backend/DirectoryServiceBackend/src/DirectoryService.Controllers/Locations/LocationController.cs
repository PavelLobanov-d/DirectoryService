using DirectoryService.Contracts;
using DirectoryService.Contracts.Locations;
using DirectoryService.Core.Locations.Attachments;
using DirectoryService.Core.Locations.Commands.Create;
using DirectoryService.Core.Locations.Commands.Delete;
using DirectoryService.Core.Locations.Commands.Restore;
using DirectoryService.Core.Locations.Commands.Update;
using DirectoryService.Core.Locations.Queries.Get;
using DirectoryService.Core.Locations.Queries.GetById;
using DirectoryService.Core.Locations.Queries.GetTop;
using Microsoft.AspNetCore.Mvc;

namespace DirectoryService.Controllers.Locations;


[ApiController]
[Route("locations")]
public class LocationController : ControllerBase
{    
    [HttpPost]
    [ProducesResponseType<Envelope<CreatedObjectGuid>>(201)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(400)]
    [ProducesResponseType<Envelope>(404)]
    [ProducesResponseType<Envelope>(409)]
    public async Task<EndPointResult<CreatedObjectGuid>> CreateAsync(
        [FromServices] ICommandHandler<CreatedObjectGuid, LocationCreateCommand> handler,
        [FromBody] CreateLocationDto request,
        CancellationToken cancellationToken)
    {
        var command = new LocationCreateCommand(request);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpGet]
    [ProducesResponseType<Envelope<PagedResult<LocationListItemDto>>>(200)]
    [ProducesResponseType<Envelope>(400)]
    [ProducesResponseType<Envelope>(500)]
    public async Task<EndPointResult<PagedResult<LocationListItemDto>>> GetAsync(
        [FromServices] ICommandHandler<PagedResult<LocationListItemDto>, LocationGetCommand> handler,
        [FromQuery] GetLocationsRequest request,
        CancellationToken cancellationToken)
    {
        var command = new LocationGetCommand(request);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpGet("top")]
    [ProducesResponseType<Envelope<List<GetLocationsByDepartmentsCount>>>(200)]
    [ProducesResponseType<Envelope>(500)]
    public async Task<EndPointResult<List<GetLocationsByDepartmentsCount>>> GetTopAsync(
        [FromServices] ICommandHandler<List<GetLocationsByDepartmentsCount>, GetLocationsTopCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new GetLocationsTopCommand();
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpGet("{locationId:guid}")]
    [ProducesResponseType<Envelope<GetLocationResponse>>(200)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(404)]
    public async Task<EndPointResult<GetLocationResponse>> GetByIdAsync(
        [FromServices] ICommandHandler<GetLocationResponse, LocationGetByIdCommand> handler,
        [FromRoute] Guid locationId,
        [FromQuery] bool? isDeleted,
        CancellationToken cancellationToken)
    {
        var command = new LocationGetByIdCommand(locationId, isDeleted);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpPut("{locationId:guid}")]
    [ProducesResponseType<Envelope<bool>>(200)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(400)]
    [ProducesResponseType<Envelope>(404)]
    [ProducesResponseType<Envelope>(409)]
    public async Task<EndPointResult<bool>> UpdateAsync(
        [FromServices] ICommandHandler<bool, LocationUpdateCommand> handler,
        [FromRoute] Guid locationId,
        [FromBody] UpdateLocationDto request,
        CancellationToken cancellationToken)
    {
        var command = new LocationUpdateCommand(locationId, request);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpDelete("{locationId:guid}")]
    [ProducesResponseType<Envelope<bool>>(200)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(404)]
    public async Task<EndPointResult<bool>> DeleteAsync(
        [FromServices] ICommandHandler<bool, LocationDeleteCommand> handler,
        [FromRoute] Guid locationId,
        CancellationToken cancellationToken)
    {
        var command = new LocationDeleteCommand(locationId);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpPost("{locationId:guid}/restore")]
    [ProducesResponseType<Envelope<bool>>(200)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(404)]
    [ProducesResponseType<Envelope>(409)]
    public async Task<EndPointResult<bool>> RestoreAsync(
        [FromServices] ICommandHandler<bool, LocationRestoreCommand> handler,
        [FromRoute] Guid locationId,
        CancellationToken cancellationToken)
    {
        var command = new LocationRestoreCommand(locationId);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpPost("{locationId:guid}/attachments")]
    [ProducesResponseType<Envelope<CreatedObjectGuid>>(201)]
    [ProducesResponseType<Envelope>(400)]
    [ProducesResponseType<Envelope>(404)]
    [ProducesResponseType<Envelope>(409)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(503)]
    public async Task<EndPointResult<CreatedObjectGuid>> AttachFileAsync(
        [FromServices] ICommandHandler<CreatedObjectGuid, AttachLocationFileCommand> handler,
        [FromRoute] Guid locationId,
        [FromBody] AttachLocationFileRequest request,
        CancellationToken cancellationToken)
    {
        var command = new AttachLocationFileCommand(locationId, request.MediaAssetId, request.Kind);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpPut("{locationId:guid}/attachments/{attachmentId:guid}")]
    [ProducesResponseType<Envelope<bool>>(200)]
    [ProducesResponseType<Envelope>(400)]
    [ProducesResponseType<Envelope>(404)]
    [ProducesResponseType<Envelope>(409)]
    [ProducesResponseType<Envelope>(500)]
    [ProducesResponseType<Envelope>(503)]
    public async Task<EndPointResult<bool>> ReplaceFileAsync(
        [FromServices] ICommandHandler<bool, ReplaceLocationFileCommand> handler,
        [FromRoute] Guid locationId,
        [FromRoute] Guid attachmentId,
        [FromBody] ReplaceLocationFileRequest request,
        CancellationToken cancellationToken)
    {
        var command = new ReplaceLocationFileCommand(locationId, attachmentId, request.MediaAssetId);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }

    [HttpDelete("{locationId:guid}/attachments/{attachmentId:guid}")]
    [ProducesResponseType<Envelope<bool>>(200)]
    [ProducesResponseType<Envelope>(400)]
    [ProducesResponseType<Envelope>(404)]
    [ProducesResponseType<Envelope>(500)]
    public async Task<EndPointResult<bool>> DeleteFileAsync(
        [FromServices] ICommandHandler<bool, DeleteLocationFileCommand> handler,
        [FromRoute] Guid locationId,
        [FromRoute] Guid attachmentId,
        CancellationToken cancellationToken)
    {
        var command = new DeleteLocationFileCommand(locationId, attachmentId);
        return await handler.ExecuteAsync(command, cancellationToken).ConfigureAwait(false);
    }
}
