using FileService.Client;
using FileService.Contracts;

namespace DirectoryService.FileServiceAdapter;

public sealed class FileServiceConsumer
{
    private readonly IFileServiceClient _client;

    public FileServiceConsumer(IFileServiceClient client)
    {
        _client = client;
    }

    public Task<FileServiceResult<FileMetadata>> GetMetadataAsync(
        Guid fileId,
        CancellationToken cancellationToken = default) =>
        _client.GetMetadataAsync(fileId, cancellationToken);

    public Task<FileServiceResult<FileContentUrl>> GetContentUrlAsync(
        Guid fileId,
        CancellationToken cancellationToken = default) =>
        _client.GetContentUrlAsync(fileId, cancellationToken);

    public Task<FileServiceResult<FileState>> GetStateAsync(
        Guid fileId,
        CancellationToken cancellationToken = default) =>
        _client.GetStateAsync(fileId, cancellationToken);
}
