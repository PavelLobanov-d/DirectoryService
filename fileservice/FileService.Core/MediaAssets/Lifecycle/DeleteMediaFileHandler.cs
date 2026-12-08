using CSharpFunctionalExtensions;
using FileService.Domain;
using FileService.Domain.MediaAssets;
using Shared.Core.Abstractions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.MediaAssets.Lifecycle;

public sealed class DeleteMediaFileHandler
    : ICommandHandler<MediaFileLifecycleResponse, DeleteMediaFileCommand>
{
    private readonly IMediaAssetsRepository _repository;
    private readonly MediaStorageCleanupService _cleanupService;

    public DeleteMediaFileHandler(
        IMediaAssetsRepository repository,
        MediaStorageCleanupService cleanupService)
    {
        _repository = repository;
        _cleanupService = cleanupService;
    }

    public async Task<Result<MediaFileLifecycleResponse, Errors>> ExecuteAsync(
        DeleteMediaFileCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.FileId == Guid.Empty)
            return FileErrors.InvalidAssetId().ToErrors();

        Result<MediaAsset?, Error> assetResult = await _repository
            .GetByIdAsync(new MediaAssetId(command.FileId), cancellationToken)
            .ConfigureAwait(false);

        if (assetResult.IsFailure)
            return assetResult.Error.ToErrors();

        MediaAsset? asset = assetResult.Value;

        if (asset is null)
            return FileErrors.AssetNotFound(command.FileId).ToErrors();

        await _cleanupService.CleanupAsync(asset, cancellationToken).ConfigureAwait(false);

        if (asset.Status == MediaStatus.Deleted)
            return new MediaFileLifecycleResponse(asset.Id.Value, asset.Status.ToString());

        UnitResult<Error> deleteResult = asset.Delete(DateTime.UtcNow);
        if (deleteResult.IsFailure)
            return deleteResult.Error.ToErrors();

        UnitResult<Error> saveResult = await _repository
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

        if (saveResult.IsFailure)
            return saveResult.Error.ToErrors();

        return new MediaFileLifecycleResponse(asset.Id.Value, asset.Status.ToString());
    }
}
