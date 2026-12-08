using CSharpFunctionalExtensions;
using DirectoryService.Core.Database;
using DirectoryService.Core.Locations.Attachments;
using DirectoryService.Domain.Locations;
using Microsoft.EntityFrameworkCore;

namespace DirectoryService.Infrastructure.PostgreSQL.Repositories;

internal sealed class LocationAttachmentsRepository : ILocationAttachmentsRepository
{
    private readonly IDirectoryServiceDbContext _dbContext;

    public LocationAttachmentsRepository(IDirectoryServiceDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result<LocationAttachment?, Error>> GetByIdAsync(
        Guid locationId,
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            LocationAttachment? attachment = await _dbContext.LocationAttachments
                .SingleOrDefaultAsync(
                    item => item.Id == new LocationAttachmentId(attachmentId) &&
                            item.LocationId == new LocationId(locationId),
                    cancellationToken)
                .ConfigureAwait(false);

            return attachment;
        }
        catch (Exception exception) when (exception is InvalidOperationException or DbUpdateException)
        {
            return Error.Failure("location.attachment.query_failed", "Не удалось загрузить вложение локации.");
        }
    }

    public async Task<Result<IReadOnlyList<LocationAttachment>, Error>> GetByLocationAsync(
        Guid locationId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            List<LocationAttachment> attachments = await _dbContext.LocationAttachments
                .Where(item => item.LocationId == new LocationId(locationId))
                .OrderBy(item => item.AttachedAt)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            return attachments;
        }
        catch (Exception exception) when (exception is InvalidOperationException or DbUpdateException)
        {
            return Error.Failure("location.attachment.list_failed", "Не удалось загрузить вложения локации.");
        }
    }

    public async Task<Result<Guid, Error>> AddAsync(
        LocationAttachment attachment,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _dbContext.LocationAttachments.AddAsync(attachment, cancellationToken).ConfigureAwait(false);
            return attachment.Id.Value;
        }
        catch (Exception exception) when (exception is InvalidOperationException or DbUpdateException)
        {
            return Error.Failure("location.attachment.add_failed", "Не удалось добавить вложение локации.");
        }
    }

    public Task<Result<bool, Error>> UpdateAsync(
        LocationAttachment attachment,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _dbContext.LocationAttachments.Update(attachment);
            return Task.FromResult(Result.Success<bool, Error>(true));
        }
        catch (Exception exception) when (exception is InvalidOperationException or DbUpdateException)
        {
            return Task.FromResult(Result.Failure<bool, Error>(
                Error.Failure("location.attachment.update_failed", "Не удалось изменить вложение локации.")));
        }
    }

    public Task<Result<bool, Error>> DeleteAsync(
        LocationAttachment attachment,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _dbContext.LocationAttachments.Remove(attachment);
            return Task.FromResult(Result.Success<bool, Error>(true));
        }
        catch (Exception exception) when (exception is InvalidOperationException or DbUpdateException)
        {
            return Task.FromResult(Result.Failure<bool, Error>(
                Error.Failure("location.attachment.delete_failed", "Не удалось удалить вложение локации.")));
        }
    }

    public async Task<Result<bool, Error>> SaveAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            int result = await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return result > 0;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Error.Conflict("location.attachment.concurrency", "Вложение локации изменено другим запросом.");
        }
        catch (DbUpdateException)
        {
            return Error.Conflict("location.attachment.save_failed", "Не удалось сохранить вложение локации.");
        }
    }
}
