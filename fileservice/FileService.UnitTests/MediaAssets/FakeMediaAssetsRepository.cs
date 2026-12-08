using CSharpFunctionalExtensions;
using FileService.Core.MediaAssets;
using FileService.Domain.MediaAssets;
using Shared.Kernel.ErrorsShared;

namespace FileService.UnitTests.MediaAssets;

internal sealed class FakeMediaAssetsRepository : IMediaAssetsRepository
{
    public MediaAsset? Asset { get; set; }

    public Guid? AddedAssetId { get; private set; }

    public int SaveCount { get; private set; }

    public Error? SaveError { get; set; }

    public Task<UnitResult<Error>> AddAsync(
        MediaAsset asset,
        CancellationToken cancellationToken = default)
    {
        Asset = asset;
        AddedAssetId = asset.Id.Value;

        return Task.FromResult(UnitResult.Success<Error>());
    }

    public Task<Result<MediaAsset?, Error>> GetByIdAsync(
        MediaAssetId id,
        CancellationToken cancellationToken = default)
    {
        MediaAsset? found = Asset is not null && Asset.Id == id ? Asset : null;

        return Task.FromResult(Result.Success<MediaAsset?, Error>(found));
    }

    public Task<UnitResult<Error>> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveCount++;

        return Task.FromResult(
            SaveError is null
                ? UnitResult.Success<Error>()
                : UnitResult.Failure(SaveError));
    }
}
