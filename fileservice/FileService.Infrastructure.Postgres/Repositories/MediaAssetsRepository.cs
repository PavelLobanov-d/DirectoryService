using CSharpFunctionalExtensions;
using FileService.Core.MediaAssets;
using FileService.Domain.MediaAssets;
using FileService.Infrastructure.Postgres.Database;
using Microsoft.EntityFrameworkCore;
using Shared.Kernel.ErrorsShared;

namespace FileService.Infrastructure.Postgres.Repositories;

internal sealed class MediaAssetsRepository : IMediaAssetsRepository
{
    private readonly FileServiceDbContext _dbContext;

    public MediaAssetsRepository(FileServiceDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<UnitResult<Error>> AddAsync(
        MediaAsset asset,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _dbContext.MediaAssets.AddAsync(asset, cancellationToken).ConfigureAwait(false);
            return UnitResult.Success<Error>();
        }
        catch (Exception ex) when (ex is InvalidOperationException or DbUpdateException)
        {
            return Error.Failure("media.repository.add_failed", "Не удалось добавить медиафайл в единицу работы.");
        }
    }

    public async Task<Result<MediaAsset?, Error>> GetByIdAsync(
        MediaAssetId id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            MediaAsset? asset = await _dbContext.MediaAssets
                .Include(item => item.Storage)
                .SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
                .ConfigureAwait(false);

            return asset;
        }
        catch (Exception ex) when (ex is InvalidOperationException or DbUpdateException)
        {
            return Error.Failure("media.repository.get_failed", "Не удалось загрузить медиафайл.");
        }
    }

    public async Task<Result<IReadOnlyList<MediaAsset>, Error>> GetReadyByTargetAsync(
        string targetEntityType,
        Guid targetEntityId,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        try
        {
            List<MediaAsset> assets = await _dbContext.MediaAssets
                .Include(item => item.Storage)
                .Where(item => item.Status == MediaStatus.Ready &&
                               item.TargetEntityType == targetEntityType &&
                               item.TargetEntityId == targetEntityId)
                .OrderByDescending(item => item.CreatedAt)
                .Skip(skip)
                .Take(take)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            return assets;
        }
        catch (Exception ex) when (ex is InvalidOperationException or DbUpdateException)
        {
            return Error.Failure("media.repository.list_failed", "Не удалось загрузить список медиафайлов.");
        }
    }

    public async Task<UnitResult<Error>> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return UnitResult.Success<Error>();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Error.Conflict("media.repository.concurrency", "Медиафайл изменён другим запросом.");
        }
        catch (DbUpdateException)
        {
            return Error.Conflict("media.repository.save_failed", "Не удалось сохранить медиафайл.");
        }
    }
}
