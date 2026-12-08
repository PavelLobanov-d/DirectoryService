using CSharpFunctionalExtensions;
using DirectoryService.Domain.Locations;
using Microsoft.Extensions.Logging;

namespace DirectoryService.Core.Locations.Attachments;

public sealed class DeleteLocationFileHandler
    : ICommandHandler<bool, DeleteLocationFileCommand>
{
    private readonly ILocationAttachmentsRepository _attachmentsRepository;
    private readonly ILogger<DeleteLocationFileHandler> _logger;

    public DeleteLocationFileHandler(
        ILocationAttachmentsRepository attachmentsRepository,
        ILogger<DeleteLocationFileHandler> logger)
    {
        _attachmentsRepository = attachmentsRepository;
        _logger = logger;
    }

    public async Task<Result<bool, Errors>> ExecuteAsync(
        DeleteLocationFileCommand command,
        CancellationToken cancellationToken)
    {
        if (command.LocationId == Guid.Empty)
            return Error.Validation("location.id.required", "Идентификатор локации обязателен.", "locationId").ToErrors();

        if (command.AttachmentId == Guid.Empty)
            return LocationAttachmentErrors.AttachmentNotFound(command.AttachmentId).ToErrors();

        Result<LocationAttachment?, Error> attachmentResult = await _attachmentsRepository
            .GetByIdAsync(command.LocationId, command.AttachmentId, cancellationToken)
            .ConfigureAwait(false);

        if (attachmentResult.IsFailure)
            return attachmentResult.Error.ToErrors();

        if (attachmentResult.Value is null)
            return LocationAttachmentErrors.AttachmentNotFound(command.AttachmentId).ToErrors();

        Result<bool, Error> deleteResult = await _attachmentsRepository
            .DeleteAsync(attachmentResult.Value, cancellationToken)
            .ConfigureAwait(false);

        if (deleteResult.IsFailure)
            return deleteResult.Error.ToErrors();

        Result<bool, Error> saveResult = await _attachmentsRepository
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);

        if (saveResult.IsFailure)
            return saveResult.Error.ToErrors();

        _logger.LogInformation(
            "Attachment {AttachmentId} detached from location {LocationId}",
            command.AttachmentId,
            command.LocationId);

        return true;
    }
}
