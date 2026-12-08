using System.Data;
using CSharpFunctionalExtensions;
using Dapper;
using DirectoryService.Contracts.Locations;
using DirectoryService.Core.Database;
using DirectoryService.Core.Locations.Attachments;
using DirectoryService.Domain.Locations;
using FileService.Client;
using FileService.Contracts;
using Microsoft.Extensions.Logging;

namespace DirectoryService.Core.Locations.Queries.GetById;

public class LocationGetByIdHandler : ICommandHandler<GetLocationResponse, LocationGetByIdCommand>
{
    private const string Sql = """
        SELECT l.id,
               l.name,
               l.address,
               l.created_at AS "CreatedAt",
               l.deleted_at AS "DeletedAt",
               ARRAY(
                   SELECT dl.department_id
                   FROM department_locations dl
                   WHERE dl.location_id = l.id
                   ORDER BY dl.department_id
               ) AS departmentids
        FROM locations l
        WHERE l.id = @locationId
          AND (l.deleted_at IS NOT NULL) = COALESCE(@isDeleted, FALSE);
        """;

    private readonly IDbConnectionFactory _connectionFactory;
    private readonly ILocationAttachmentsRepository _attachmentsRepository;
    private readonly IFileServiceClient _fileServiceClient;
    private readonly ILogger<LocationGetByIdHandler> _logger;

    public LocationGetByIdHandler(
        IDbConnectionFactory connectionFactory,
        ILocationAttachmentsRepository attachmentsRepository,
        IFileServiceClient fileServiceClient,
        ILogger<LocationGetByIdHandler> logger)
    {
        _connectionFactory = connectionFactory;
        _attachmentsRepository = attachmentsRepository;
        _fileServiceClient = fileServiceClient;
        _logger = logger;
    }

    public async Task<Result<GetLocationResponse, Errors>> ExecuteAsync(
        LocationGetByIdCommand command,
        CancellationToken cancellationToken)
    {
        using IDbConnection connection = await _connectionFactory
            .CreateConnectionAsync(cancellationToken)
            .ConfigureAwait(false);

        LocationRow? row = await connection
            .QuerySingleOrDefaultAsync<LocationRow>(new CommandDefinition(
                Sql,
                new
                {
                    locationId = command.LocationId,
                    isDeleted = command.IsDeleted,
                },
                cancellationToken: cancellationToken))
            .ConfigureAwait(false);

        if (row is null)
        {
            _logger.LogInformation("Location {LocationId} not found", command.LocationId);
            return GeneralErrors.NotFound(command.LocationId, "Location").ToErrors();
        }

        Result<IReadOnlyList<LocationAttachment>, Error> attachmentsResult = await _attachmentsRepository
            .GetByLocationAsync(command.LocationId, cancellationToken)
            .ConfigureAwait(false);

        if (attachmentsResult.IsFailure)
        {
            _logger.LogError(
                "Failed to load attachments for location {LocationId}: {Error}",
                command.LocationId,
                attachmentsResult.Error.Message);

            return GeneralErrors.Failure("ошибка загрузки вложений локации").ToErrors();
        }

        var attachments = new List<LocationAttachmentResponse>(attachmentsResult.Value.Count);

        foreach (LocationAttachment attachment in attachmentsResult.Value)
        {
            attachments.Add(await EnrichAttachmentAsync(attachment, cancellationToken).ConfigureAwait(false));
        }

        return new GetLocationResponse(
            row.Id,
            row.Name,
            row.Address,
            row.CreatedAt,
            row.DeletedAt,
            row.DepartmentIds?.ToList() ?? [],
            attachments);
    }

    private async Task<LocationAttachmentResponse> EnrichAttachmentAsync(
        LocationAttachment attachment,
        CancellationToken cancellationToken)
    {
        FileServiceResult<FileDescriptor> result = await _fileServiceClient
            .GetFileAsync(attachment.MediaAssetId, cancellationToken)
            .ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            LocationFileAvailability availability = result.Error!.Kind switch
            {
                FileServiceErrorKind.NotFound => LocationFileAvailability.Missing,
                _ => LocationFileAvailability.Unavailable,
            };

            if (availability == LocationFileAvailability.Unavailable)
            {
                _logger.LogWarning(
                    "File Service is unavailable for asset {MediaAssetId}: {Error}",
                    attachment.MediaAssetId,
                    result.Error.Message);
            }

            return LocalAttachment(attachment, availability);
        }

        FileDescriptor file = result.Value;
        bool isStale = IsMetadataStale(attachment, file);
        bool hasContentUrl = !string.IsNullOrWhiteSpace(file.DownloadUrl);

        LocationFileAvailability fileAvailability =
            hasContentUrl && string.Equals(file.Status, FileStatuses.Ready, StringComparison.Ordinal)
                ? LocationFileAvailability.Available
                : LocationFileAvailability.NoContentUrl;

        return new LocationAttachmentResponse(
            attachment.Id.Value,
            attachment.MediaAssetId,
            attachment.Kind.ToString(),
            file.FileName,
            file.ContentType,
            file.SizeBytes,
            file.Purpose,
            attachment.AttachedAt,
            attachment.UpdatedAt,
            fileAvailability,
            isStale,
            hasContentUrl ? file.DownloadUrl : null,
            hasContentUrl ? file.ExpiresAtUtc : null);
    }

    private static LocationAttachmentResponse LocalAttachment(
        LocationAttachment attachment,
        LocationFileAvailability availability) =>
        new(
            attachment.Id.Value,
            attachment.MediaAssetId,
            attachment.Kind.ToString(),
            attachment.FileName,
            attachment.ContentType,
            attachment.SizeBytes,
            attachment.Purpose,
            attachment.AttachedAt,
            attachment.UpdatedAt,
            availability,
            IsMetadataStale: false,
            ContentUrl: null,
            ContentUrlExpiresAtUtc: null);

    private static bool IsMetadataStale(LocationAttachment attachment, FileDescriptor file) =>
        !string.Equals(attachment.FileName, file.FileName, StringComparison.Ordinal) ||
        !string.Equals(attachment.ContentType, file.ContentType, StringComparison.OrdinalIgnoreCase) ||
        attachment.SizeBytes != file.SizeBytes ||
        !string.Equals(attachment.Purpose, file.Purpose, StringComparison.Ordinal);

    private sealed class LocationRow
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = null!;
        public string Address { get; set; } = null!;
        public DateTime CreatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }
        public Guid[]? DepartmentIds { get; set; }
    }
}
