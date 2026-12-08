using FileService.Client;
using FileService.Contracts;

namespace DirectoryService.IntegrationTests.Infrastructure;

public sealed class TestFileServiceClient : IFileServiceClient
{
    private FileServiceResult<FileDescriptor> _file = NotFound();
    private FileServiceResult<FileMetadata> _metadata = NotFoundMetadata();

    public void Reset()
    {
        _file = NotFound();
        _metadata = NotFoundMetadata();
    }

    public void SetReady(
        Guid mediaAssetId,
        string fileName = "office-photo.png",
        string contentType = "image/png",
        long sizeBytes = 1024,
        string purpose = "OfficePhoto")
    {
        var descriptor = new FileDescriptor(
            mediaAssetId,
            fileName,
            FileStatuses.Ready,
            contentType,
            sizeBytes,
            purpose,
            IsTemporary: false,
            TargetEntityType: "Location",
            TargetEntityId: null,
            CreatedAtUtc: DateTime.UtcNow,
            DownloadUrl: $"http://file-service.test/files/{mediaAssetId}",
            Method: "GET",
            ExpiresAtUtc: DateTime.UtcNow.AddMinutes(10));

        _file = FileServiceResult<FileDescriptor>.Success(descriptor);
        _metadata = FileServiceResult<FileMetadata>.Success(new FileMetadata(
            descriptor.FileId,
            descriptor.FileName,
            descriptor.Status,
            descriptor.ContentType,
            descriptor.SizeBytes,
            descriptor.Purpose,
            descriptor.IsTemporary,
            descriptor.TargetEntityType,
            descriptor.TargetEntityId,
            descriptor.CreatedAtUtc));
    }

    public void SetStatus(Guid mediaAssetId, string status)
    {
        var file = new FileDescriptor(
            mediaAssetId,
            "office-photo.png",
            status,
            "image/png",
            1024,
            "OfficePhoto",
            IsTemporary: false,
            TargetEntityType: "Location",
            TargetEntityId: null,
            CreatedAtUtc: DateTime.UtcNow,
            DownloadUrl: null,
            Method: null,
            ExpiresAtUtc: null);

        _file = FileServiceResult<FileDescriptor>.Success(file);
        _metadata = FileServiceResult<FileMetadata>.Success(new FileMetadata(
            file.FileId,
            file.FileName,
            file.Status,
            file.ContentType,
            file.SizeBytes,
            file.Purpose,
            file.IsTemporary,
            file.TargetEntityType,
            file.TargetEntityId,
            file.CreatedAtUtc));
    }

    public void SetUnavailable()
    {
        var error = new FileServiceError(
            FileServiceErrorKind.Network,
            "file_service.network",
            "File Service is unavailable.",
            HttpStatusCode: null,
            IsTransient: true);

        _file = FileServiceResult<FileDescriptor>.Failure(error);
        _metadata = FileServiceResult<FileMetadata>.Failure(error);
    }

    public Task<FileServiceResult<FileDescriptor>> GetFileAsync(
        Guid fileId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_file);

    public Task<FileServiceResult<FileMetadata>> GetMetadataAsync(
        Guid fileId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_metadata);

    public Task<FileServiceResult<FileContentUrl>> GetContentUrlAsync(
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        if (!_file.IsSuccess || string.IsNullOrWhiteSpace(_file.Value.DownloadUrl))
        {
            return Task.FromResult(FileServiceResult<FileContentUrl>.Failure(new FileServiceError(
                FileServiceErrorKind.Conflict,
                FileServiceErrorCodes.DownloadNotReady,
                "File has no content URL.",
                HttpStatusCode: 409,
                IsTransient: false)));
        }

        FileDescriptor file = _file.Value;

        return Task.FromResult(FileServiceResult<FileContentUrl>.Success(new FileContentUrl(
            file.FileId,
            file.DownloadUrl!,
            file.Method!,
            file.ExpiresAtUtc!.Value)));
    }

    public Task<FileServiceResult<FileState>> GetStateAsync(
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        if (!_file.IsSuccess)
            return Task.FromResult(FileServiceResult<FileState>.Failure(_file.Error!));

        FileDescriptor file = _file.Value;

        return Task.FromResult(FileServiceResult<FileState>.Success(new FileState(
            file.FileId,
            file.Status,
            string.Equals(file.Status, FileStatuses.Ready, StringComparison.Ordinal),
            !string.IsNullOrWhiteSpace(file.DownloadUrl))));
    }

    public Task<FileServiceResult<IReadOnlyList<FileDescriptor>>> GetFilesByTargetAsync(
        string targetEntityType,
        Guid targetEntityId,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<FileDescriptor> files = _file.IsSuccess ? [_file.Value] : [];

        return Task.FromResult(FileServiceResult<IReadOnlyList<FileDescriptor>>.Success(files));
    }

    private static FileServiceResult<FileDescriptor> NotFound() =>
        FileServiceResult<FileDescriptor>.Failure(new FileServiceError(
            FileServiceErrorKind.NotFound,
            FileServiceErrorCodes.AssetNotFound,
            "File was not found.",
            HttpStatusCode: 404,
            IsTransient: false));

    private static FileServiceResult<FileMetadata> NotFoundMetadata() =>
        FileServiceResult<FileMetadata>.Failure(new FileServiceError(
            FileServiceErrorKind.NotFound,
            FileServiceErrorCodes.AssetNotFound,
            "File was not found.",
            HttpStatusCode: 404,
            IsTransient: false));
}
