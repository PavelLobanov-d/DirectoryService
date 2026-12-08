using CSharpFunctionalExtensions;

namespace DirectoryService.Domain.Locations;

public sealed class LocationAttachment
{
    private LocationAttachment()
    {
    }

    private LocationAttachment(
        LocationAttachmentId id,
        LocationId locationId,
        Guid mediaAssetId,
        LocationAttachmentKind kind,
        string fileName,
        string contentType,
        long sizeBytes,
        string purpose,
        DateTime attachedAt,
        DateTime updatedAt)
    {
        Id = id;
        LocationId = locationId;
        MediaAssetId = mediaAssetId;
        Kind = kind;
        FileName = fileName;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        Purpose = purpose;
        AttachedAt = attachedAt;
        UpdatedAt = updatedAt;
    }

    public LocationAttachmentId Id { get; private set; } = null!;

    public LocationId LocationId { get; private set; } = null!;

    public Guid MediaAssetId { get; private set; }

    public LocationAttachmentKind Kind { get; private set; }

    public string FileName { get; private set; } = null!;

    public string ContentType { get; private set; } = null!;

    public long SizeBytes { get; private set; }

    public string Purpose { get; private set; } = null!;

    public DateTime AttachedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public static Result<LocationAttachment, Error> Create(
        LocationId locationId,
        Guid mediaAssetId,
        LocationAttachmentKind kind,
        string fileName,
        string contentType,
        long sizeBytes,
        string purpose,
        DateTime attachedAt)
    {
        Error? validationError = Validate(
            locationId,
            mediaAssetId,
            fileName,
            contentType,
            sizeBytes,
            purpose);

        if (validationError is not null)
            return validationError;

        DateTime utcNow = ToUtc(attachedAt);

        return new LocationAttachment(
            new LocationAttachmentId(Guid.CreateVersion7()),
            locationId,
            mediaAssetId,
            kind,
            fileName.Trim(),
            contentType.Trim().ToLowerInvariant(),
            sizeBytes,
            purpose.Trim(),
            utcNow,
            utcNow);
    }

    public UnitResult<Error> Replace(
        Guid mediaAssetId,
        string fileName,
        string contentType,
        long sizeBytes,
        string purpose,
        DateTime updatedAt)
    {
        Error? validationError = Validate(
            LocationId,
            mediaAssetId,
            fileName,
            contentType,
            sizeBytes,
            purpose);

        if (validationError is not null)
            return validationError;

        MediaAssetId = mediaAssetId;
        FileName = fileName.Trim();
        ContentType = contentType.Trim().ToLowerInvariant();
        SizeBytes = sizeBytes;
        Purpose = purpose.Trim();
        UpdatedAt = ToUtc(updatedAt);

        return UnitResult.Success<Error>();
    }

    private static Error? Validate(
        LocationId? locationId,
        Guid mediaAssetId,
        string? fileName,
        string? contentType,
        long sizeBytes,
        string? purpose)
    {
        if (locationId is null || locationId.Value == Guid.Empty)
            return Error.Validation("location.id.required", "Идентификатор локации обязателен.", "locationId");

        if (mediaAssetId == Guid.Empty)
            return Error.Validation("location.attachment.asset_id_required", "Идентификатор файла обязателен.", "mediaAssetId");

        if (string.IsNullOrWhiteSpace(fileName) || fileName.Trim().Length > 255)
            return Error.Validation("location.attachment.file_name_invalid", "Имя файла некорректно.", "fileName");

        if (string.IsNullOrWhiteSpace(contentType) || contentType.Trim().Length > 127)
            return Error.Validation("location.attachment.content_type_invalid", "Тип содержимого некорректен.", "contentType");

        if (sizeBytes <= 0)
            return Error.Validation("location.attachment.size_invalid", "Размер файла должен быть больше нуля.", "sizeBytes");

        if (string.IsNullOrWhiteSpace(purpose) || purpose.Trim().Length > 32)
            return Error.Validation("location.attachment.purpose_invalid", "Назначение файла некорректно.", "purpose");

        return null;
    }

    private static DateTime ToUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
}
