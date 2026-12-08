using FileService.Contracts;

namespace FileService.Client;

public interface IFileServiceClient
{
    Task<FileServiceResult<FileDescriptor>> GetFileAsync(
        Guid fileId,
        CancellationToken cancellationToken = default);

    Task<FileServiceResult<FileMetadata>> GetMetadataAsync(
        Guid fileId,
        CancellationToken cancellationToken = default);

    Task<FileServiceResult<FileContentUrl>> GetContentUrlAsync(
        Guid fileId,
        CancellationToken cancellationToken = default);

    Task<FileServiceResult<FileState>> GetStateAsync(
        Guid fileId,
        CancellationToken cancellationToken = default);

    Task<FileServiceResult<IReadOnlyList<FileDescriptor>>> GetFilesByTargetAsync(
        string targetEntityType,
        Guid targetEntityId,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);
}
