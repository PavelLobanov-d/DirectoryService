using Amazon.S3;

namespace FileService.Infrastructure.S3;

/// <summary>
/// Хранит клиентов S3 для внутренних вызовов и для подписи presigned URL.
/// Подпись SigV4 включает заголовок Host. Поэтому публичный адрес нельзя получить
/// заменой хоста в уже подписанном URL — нужен отдельный клиент с публичным endpoint.
/// </summary>
public sealed class S3ClientSet : IDisposable
{
    public S3ClientSet(IAmazonS3 storageClient, IAmazonS3 presignClient)
    {
        ArgumentNullException.ThrowIfNull(storageClient);
        ArgumentNullException.ThrowIfNull(presignClient);

        StorageClient = storageClient;
        PresignClient = presignClient;
    }

    public IAmazonS3 StorageClient { get; }

    public IAmazonS3 PresignClient { get; }

    public void Dispose()
    {
        if (!ReferenceEquals(StorageClient, PresignClient))
        {
            PresignClient.Dispose();
        }

        StorageClient.Dispose();
    }
}
