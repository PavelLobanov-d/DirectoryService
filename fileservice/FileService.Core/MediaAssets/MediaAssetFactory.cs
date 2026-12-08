using CSharpFunctionalExtensions;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.ValueObjects;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.MediaAssets;

internal static class MediaAssetFactory
{
    public static Result<MediaAsset, Error> Create(
        MediaPurpose purpose,
        string? originalFileName,
        string? contentType,
        long sizeBytes,
        Guid? uploadedBy,
        string? targetEntityType,
        Guid? targetEntityId,
        bool? isTemporary,
        TimeSpan temporaryLifetime,
        DateTime utcNow)
    {
        Result<FileName, Error> fileNameResult = FileName.Create(originalFileName);
        if (fileNameResult.IsFailure)
            return fileNameResult.Error;

        Result<MimeType, Error> contentTypeResult = MimeType.Create(contentType);
        if (contentTypeResult.IsFailure)
            return contentTypeResult.Error;

        Result<MediaSize, Error> sizeResult = MediaSize.Create(sizeBytes);
        if (sizeResult.IsFailure)
            return sizeResult.Error;

        Result<UploaderId, Error> uploaderResult = UploaderId.Create(uploadedBy ?? Guid.Empty);
        if (uploaderResult.IsFailure)
            return uploaderResult.Error;

        Result<EntityReference?, Error> targetResult = CreateTarget(targetEntityType, targetEntityId);
        if (targetResult.IsFailure)
            return targetResult.Error;

        EntityReference? target = targetResult.Value;
        bool temporary = isTemporary ?? target is null;

        return MediaAsset.Create(
            purpose,
            fileNameResult.Value,
            contentTypeResult.Value,
            sizeResult.Value,
            uploaderResult.Value,
            target,
            temporary,
            temporaryLifetime,
            utcNow);
    }

    private static Result<EntityReference?, Error> CreateTarget(string? targetEntityType, Guid? targetEntityId)
    {
        bool hasType = !string.IsNullOrWhiteSpace(targetEntityType);
        bool hasId = targetEntityId is not null;

        if (!hasType && !hasId)
            return Result.Success<EntityReference?, Error>(null);

        if (!hasType || !hasId)
        {
            return Error.Validation(
                "media.target.incomplete",
                "Тип и идентификатор целевой сущности должны передаваться вместе.",
                "target");
        }

        Result<ExternalEntityType, Error> typeResult = ExternalEntityType.Create(targetEntityType);
        if (typeResult.IsFailure)
            return typeResult.Error;

        Result<EntityReference, Error> targetResult = EntityReference.Create(typeResult.Value, targetEntityId!.Value);
        if (targetResult.IsFailure)
            return targetResult.Error;

        return Result.Success<EntityReference?, Error>(targetResult.Value);
    }
}
