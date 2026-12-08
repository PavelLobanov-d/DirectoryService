using CSharpFunctionalExtensions;
using DirectoryService.Domain.Locations;

namespace DirectoryService.Core.Locations.Attachments;

public interface ILocationAttachmentsRepository
{
    Task<Result<LocationAttachment?, Error>> GetByIdAsync(
        Guid locationId,
        Guid attachmentId,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<LocationAttachment>, Error>> GetByLocationAsync(
        Guid locationId,
        CancellationToken cancellationToken = default);

    Task<Result<Guid, Error>> AddAsync(
        LocationAttachment attachment,
        CancellationToken cancellationToken = default);

    Task<Result<bool, Error>> UpdateAsync(
        LocationAttachment attachment,
        CancellationToken cancellationToken = default);

    Task<Result<bool, Error>> DeleteAsync(
        LocationAttachment attachment,
        CancellationToken cancellationToken = default);

    Task<Result<bool, Error>> SaveAsync(CancellationToken cancellationToken = default);
}
