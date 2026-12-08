using CSharpFunctionalExtensions;
using DirectoryService.Domain.Locations;
using Microsoft.Extensions.Logging;

namespace DirectoryService.Core.Locations.Attachments;

public sealed class ReplaceLocationFileHandler
    : ICommandHandler<bool, ReplaceLocationFileCommand>
{
    private readonly ILocationsRepository _locationsRepository;
    private readonly ILocationAttachmentsRepository _attachmentsRepository;
    private readonly LocationFileVerifier _fileVerifier;
    private readonly ILogger<ReplaceLocationFileHandler> _logger;

    public ReplaceLocationFileHandler(
        ILocationsRepository locationsRepository,
        ILocationAttachmentsRepository attachmentsRepository,
        LocationFileVerifier fileVerifier,
        ILogger<ReplaceLocationFileHandler> logger)
    {
        _locationsRepository = locationsRepository;
        _attachmentsRepository = attachmentsRepository;
        _fileVerifier = fileVerifier;
        _logger = logger;
    }

    public async Task<Result<bool, Errors>> ExecuteAsync(
        ReplaceLocationFileCommand command,
        CancellationToken cancellationToken)
    {
        if (command.LocationId == Guid.Empty)
            return Error.Validation("location.id.required", "Идентификатор локации обязателен.", "locationId").ToErrors();

        if (command.AttachmentId == Guid.Empty)
            return LocationAttachmentErrors.AttachmentNotFound(command.AttachmentId).ToErrors();

        if (command.MediaAssetId == Guid.Empty)
            return LocationAttachmentErrors.InvalidMediaAssetId().ToErrors();

        Result<Location?, Error> locationResult = await _locationsRepository
            .GetByIdAsync(command.LocationId, cancellationToken)
            .ConfigureAwait(false);

        if (locationResult.IsFailure)
            return locationResult.Error.ToErrors();

        if (locationResult.Value is null)
            return GeneralErrors.NotFound(command.LocationId, "Location").ToErrors();

        Result<LocationAttachment?, Error> attachmentResult = await _attachmentsRepository
            .GetByIdAsync(command.LocationId, command.AttachmentId, cancellationToken)
            .ConfigureAwait(false);

        if (attachmentResult.IsFailure)
            return attachmentResult.Error.ToErrors();

        if (attachmentResult.Value is null)
            return LocationAttachmentErrors.AttachmentNotFound(command.AttachmentId).ToErrors();

        Result<VerifiedLocationFile, Error> verifyResult = await _fileVerifier
            .VerifyAsync(command.MediaAssetId, cancellationToken)
            .ConfigureAwait(false);

        if (verifyResult.IsFailure)
            return verifyResult.Error.ToErrors();

        VerifiedLocationFile file = verifyResult.Value;

        UnitResult<Error> replaceResult = attachmentResult.Value.Replace(
            file.MediaAssetId,
            file.FileName,
            file.ContentType,
            file.SizeBytes,
            file.Purpose,
            DateTime.UtcNow);

        if (replaceResult.IsFailure)
            return replaceResult.Error.ToErrors();

        Result<bool, Error> updateResult = await _attachmentsRepository
            .UpdateAsync(attachmentResult.Value, cancellationToken)
            .ConfigureAwait(false);

        if (updateResult.IsFailure)
            return updateResult.Error.ToErrors();

        Result<bool, Error> saveResult = await _attachmentsRepository
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);

        if (saveResult.IsFailure)
            return saveResult.Error.ToErrors();

        _logger.LogInformation(
            "Attachment {AttachmentId} of location {LocationId} replaced with file {MediaAssetId}",
            command.AttachmentId,
            command.LocationId,
            file.MediaAssetId);

        return true;
    }
}
