using CSharpFunctionalExtensions;
using FileService.Core.Options;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.ValueObjects;
using Microsoft.Extensions.Options;
using Shared.Core.Abstractions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.MediaAssets.Register;

public sealed class RegisterMediaAssetHandler : ICommandHandler<Guid, RegisterMediaAssetCommand>
{
    private readonly IMediaAssetsRepository _repository;
    private readonly IOptions<MediaOptions> _options;

    public RegisterMediaAssetHandler(
        IMediaAssetsRepository repository,
        IOptions<MediaOptions> options)
    {
        _repository = repository;
        _options = options;
    }

    public async Task<Result<Guid, Errors>> ExecuteAsync(
        RegisterMediaAssetCommand command,
        CancellationToken cancellationToken)
    {
        Result<FileName, Error> fileNameResult = FileName.Create(command.OriginalFileName);
        if (fileNameResult.IsFailure)
            return fileNameResult.Error.ToErrors();

        Result<MimeType, Error> contentTypeResult = MimeType.Create(command.ContentType);
        if (contentTypeResult.IsFailure)
            return contentTypeResult.Error.ToErrors();

        Result<MediaSize, Error> sizeResult = MediaSize.Create(command.SizeBytes);
        if (sizeResult.IsFailure)
            return sizeResult.Error.ToErrors();

        Result<UploaderId, Error> uploaderResult = UploaderId.Create(command.UploadedBy);
        if (uploaderResult.IsFailure)
            return uploaderResult.Error.ToErrors();

        Result<EntityReference?, Error> targetResult = CreateTarget(command);
        if (targetResult.IsFailure)
            return targetResult.Error.ToErrors();

        Result<MediaAsset, Error> assetResult = MediaAsset.Create(
            command.Purpose,
            fileNameResult.Value,
            contentTypeResult.Value,
            sizeResult.Value,
            uploaderResult.Value,
            targetResult.Value,
            command.IsTemporary,
            _options.Value.TemporaryLifetime,
            DateTime.UtcNow);

        if (assetResult.IsFailure)
            return assetResult.Error.ToErrors();

        MediaAsset asset = assetResult.Value;

        UnitResult<Error> addResult = await _repository.AddAsync(asset, cancellationToken).ConfigureAwait(false);
        if (addResult.IsFailure)
            return addResult.Error.ToErrors();

        UnitResult<Error> saveResult = await _repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        if (saveResult.IsFailure)
            return saveResult.Error.ToErrors();

        return asset.Id.Value;
    }

    private static Result<EntityReference?, Error> CreateTarget(RegisterMediaAssetCommand command)
    {
        bool hasType = !string.IsNullOrWhiteSpace(command.TargetEntityType);
        bool hasId = command.TargetEntityId is not null;

        if (!hasType && !hasId)
            return Result.Success<EntityReference?, Error>(null);

        if (!hasType || !hasId)
        {
            return Error.Validation(
                "media.target.incomplete",
                "Тип и идентификатор целевой сущности должны передаваться вместе.",
                "target");
        }

        Result<ExternalEntityType, Error> typeResult = ExternalEntityType.Create(command.TargetEntityType);
        if (typeResult.IsFailure)
            return typeResult.Error;

        Result<EntityReference, Error> targetResult = EntityReference.Create(typeResult.Value, command.TargetEntityId!.Value);
        if (targetResult.IsFailure)
            return targetResult.Error;

        return Result.Success<EntityReference?, Error>(targetResult.Value);
    }
}
