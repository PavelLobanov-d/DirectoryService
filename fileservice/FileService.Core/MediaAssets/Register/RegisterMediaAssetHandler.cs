using CSharpFunctionalExtensions;
using FileService.Core.Options;
using FileService.Domain.MediaAssets;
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
        Result<MediaAsset, Error> assetResult = MediaAssetFactory.Create(
            command.Purpose,
            command.OriginalFileName,
            command.ContentType,
            command.SizeBytes,
            command.UploadedBy,
            command.TargetEntityType,
            command.TargetEntityId,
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
}
