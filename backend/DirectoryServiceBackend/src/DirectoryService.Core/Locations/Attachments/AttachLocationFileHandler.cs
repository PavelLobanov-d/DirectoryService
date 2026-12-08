using CSharpFunctionalExtensions;
using DirectoryService.Domain.Locations;
using Microsoft.Extensions.Logging;

namespace DirectoryService.Core.Locations.Attachments;

public sealed class AttachLocationFileHandler
    : ICommandHandler<CreatedObjectGuid, AttachLocationFileCommand>
{
    private readonly ILocationsRepository _locationsRepository;
    private readonly ILocationAttachmentsRepository _attachmentsRepository;
    private readonly LocationFileVerifier _fileVerifier;
    private readonly ILogger<AttachLocationFileHandler> _logger;

    public AttachLocationFileHandler(
        ILocationsRepository locationsRepository,
        ILocationAttachmentsRepository attachmentsRepository,
        LocationFileVerifier fileVerifier,
        ILogger<AttachLocationFileHandler> logger)
    {
        _locationsRepository = locationsRepository;
        _attachmentsRepository = attachmentsRepository;
        _fileVerifier = fileVerifier;
        _logger = logger;
    }

    public async Task<Result<CreatedObjectGuid, Errors>> ExecuteAsync(
        AttachLocationFileCommand command,
        CancellationToken cancellationToken)
    {
        if (command.LocationId == Guid.Empty)
            return Error.Validation("location.id.required", "Идентификатор локации обязателен.", "locationId").ToErrors();

        if (command.MediaAssetId == Guid.Empty)
            return LocationAttachmentErrors.InvalidMediaAssetId().ToErrors();

        if (!TryParseKind(command.Kind, out LocationAttachmentKind kind))
            return LocationAttachmentErrors.InvalidKind(command.Kind).ToErrors();

        Result<Location?, Error> locationResult = await _locationsRepository
            .GetByIdAsync(command.LocationId, cancellationToken)
            .ConfigureAwait(false);

        if (locationResult.IsFailure)
            return locationResult.Error.ToErrors();

        if (locationResult.Value is null)
            return GeneralErrors.NotFound(command.LocationId, "Location").ToErrors();

        Result<VerifiedLocationFile, Error> verifyResult = await _fileVerifier
            .VerifyAsync(command.MediaAssetId, cancellationToken)
            .ConfigureAwait(false);

        if (verifyResult.IsFailure)
            return verifyResult.Error.ToErrors();

        VerifiedLocationFile file = verifyResult.Value;

        Result<LocationAttachment, Error> attachmentResult = LocationAttachment.Create(
            locationResult.Value.Id,
            file.MediaAssetId,
            kind,
            file.FileName,
            file.ContentType,
            file.SizeBytes,
            file.Purpose,
            DateTime.UtcNow);

        if (attachmentResult.IsFailure)
            return attachmentResult.Error.ToErrors();

        LocationAttachment attachment = attachmentResult.Value;

        Result<Guid, Error> addResult = await _attachmentsRepository
            .AddAsync(attachment, cancellationToken)
            .ConfigureAwait(false);

        if (addResult.IsFailure)
            return addResult.Error.ToErrors();

        Result<bool, Error> saveResult = await _attachmentsRepository
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);

        if (saveResult.IsFailure)
            return saveResult.Error.ToErrors();

        _logger.LogInformation(
            "File {MediaAssetId} attached to location {LocationId}",
            file.MediaAssetId,
            command.LocationId);

        return new CreatedObjectGuid(attachment.Id.Value);
    }

    private static bool TryParseKind(string? value, out LocationAttachmentKind kind)
    {
        string actualValue = string.IsNullOrWhiteSpace(value)
            ? nameof(LocationAttachmentKind.OfficePhoto)
            : value;

        return Enum.TryParse(actualValue, ignoreCase: true, out kind) && Enum.IsDefined(kind);
    }
}
