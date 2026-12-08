using CSharpFunctionalExtensions;
using FileService.Client;
using FileService.Contracts;

namespace DirectoryService.Core.Locations.Attachments;

public sealed record VerifiedLocationFile(
    Guid MediaAssetId,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Purpose);

public sealed class LocationFileVerifier
{
    public const string OfficePhotoPurpose = "OfficePhoto";

    private static readonly HashSet<string> AllowedImageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
        "image/webp",
    };

    private readonly IFileServiceClient _fileServiceClient;

    public LocationFileVerifier(IFileServiceClient fileServiceClient)
    {
        _fileServiceClient = fileServiceClient;
    }

    public async Task<Result<VerifiedLocationFile, Error>> VerifyAsync(
        Guid mediaAssetId,
        CancellationToken cancellationToken)
    {
        FileServiceResult<FileMetadata> result = await _fileServiceClient
            .GetMetadataAsync(mediaAssetId, cancellationToken)
            .ConfigureAwait(false);

        if (!result.IsSuccess)
            return MapFailure(mediaAssetId, result.Error!);

        FileMetadata metadata = result.Value;

        if (!string.Equals(metadata.Status, FileStatuses.Ready, StringComparison.Ordinal))
            return LocationAttachmentErrors.AssetNotReady(metadata.Status);

        if (!string.Equals(metadata.Purpose, OfficePhotoPurpose, StringComparison.Ordinal))
            return LocationAttachmentErrors.InvalidPurpose(metadata.Purpose);

        if (!AllowedImageTypes.Contains(metadata.ContentType))
            return LocationAttachmentErrors.InvalidContentType(metadata.ContentType);

        return new VerifiedLocationFile(
            mediaAssetId,
            metadata.FileName,
            metadata.ContentType,
            metadata.SizeBytes,
            metadata.Purpose);
    }

    private static Error MapFailure(Guid mediaAssetId, FileServiceError error) =>
        error.Kind switch
        {
            FileServiceErrorKind.NotFound => LocationAttachmentErrors.AssetNotFound(mediaAssetId),
            FileServiceErrorKind.Network or FileServiceErrorKind.Timeout or FileServiceErrorKind.CircuitOpen =>
                LocationAttachmentErrors.FileServiceUnavailable(),
            _ => Error.Failure(
                "location.attachment.file_service_error",
                "Не удалось проверить файл в File Service."),
        };
}
