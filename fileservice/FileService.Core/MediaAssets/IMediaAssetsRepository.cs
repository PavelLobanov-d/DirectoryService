using CSharpFunctionalExtensions;
using FileService.Domain.MediaAssets;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.MediaAssets;

public interface IMediaAssetsRepository
{
    Task<UnitResult<Error>> AddAsync(MediaAsset asset, CancellationToken cancellationToken = default);

    Task<Result<MediaAsset?, Error>> GetByIdAsync(MediaAssetId id, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<MediaAsset>, Error>> GetReadyByTargetAsync(
        string targetEntityType,
        Guid targetEntityId,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<UnitResult<Error>> SaveChangesAsync(CancellationToken cancellationToken = default);
}
