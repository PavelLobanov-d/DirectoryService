using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using FileService.Core.Storage;
using FileService.Domain.MediaAssets.Storage;
using FileService.Infrastructure.Postgres.Database;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FileService.IntegrationTests.Infrastructure;

#pragma warning disable MA0004

public sealed class FileServiceTestFixture : IAsyncLifetime
{
    private const string MinioImage = "pgsty/silo:RELEASE.2026-11-12T00-00-00Z";
    private const string PostgresImage = "postgres:14.23";
    private const string MinioAccessKey = "minioadmin";
    private const string MinioSecretKey = "change-me-minio";
    private const int MinioPort = 9000;
    private const int PostgresPort = 5432;

    private IContainer _minio = null!;
    private IContainer _postgres = null!;
    private WebApplicationFactory<Program> _factory = null!;

    public string InternalEndpoint { get; private set; } = string.Empty;

    public string PublicEndpoint { get; private set; } = string.Empty;

    public string PicturesBucket { get; private set; } = string.Empty;

    public string VideosBucket { get; private set; } = string.Empty;

    public string DocumentsBucket { get; private set; } = string.Empty;

    public BucketName DocumentsBucketName { get; private set; } = null!;

    public HttpClient ApiClient { get; private set; } = null!;

    public IAmazonS3 StorageClient { get; private set; } = null!;

    public IObjectStorage ObjectStorage { get; private set; } = null!;

    public IServiceProvider Services => _factory.Services;

    public HttpMessageHandler CreateServerHandler() => _factory.Server.CreateHandler();

    public async Task InitializeAsync()
    {
        _minio = await StartMinioAsync();
        _postgres = await StartPostgresAsync();

        InternalEndpoint = GetEndpoint(_minio, MinioPort);
        PublicEndpoint = GetPublicEndpoint(_minio, MinioPort);

        string suffix = Guid.NewGuid().ToString("N")[..8];
        PicturesBucket = $"it-{suffix}-pictures";
        VideosBucket = $"it-{suffix}-videos";
        DocumentsBucket = $"it-{suffix}-documents";
        DocumentsBucketName = BucketName.Create(DocumentsBucket).Value;

        string connectionString =
            $"Host={_postgres.Hostname};Port={_postgres.GetMappedPublicPort(PostgresPort)};" +
            "Database=fileservice;Username=postgres;Password=postgres";

        IReadOnlyDictionary<string, string> settings = CreateSettings(connectionString);

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");

                foreach ((string key, string value) in settings)
                {
                    builder.UseSetting(key, value);
                }
            });

        ApiClient = _factory.CreateClient();

        StorageClient = new AmazonS3Client(
            new BasicAWSCredentials(MinioAccessKey, MinioSecretKey),
            CreateS3Config(InternalEndpoint));

        ObjectStorage = _factory.Services.GetRequiredService<IObjectStorage>();

        using IServiceScope scope = _factory.Services.CreateScope();
        FileServiceDbContext dbContext = scope.ServiceProvider.GetRequiredService<FileServiceDbContext>();
        await dbContext.Database.MigrateAsync();

        await ObjectStorage.EnsureBucketAsync(BucketName.Create(PicturesBucket).Value);
        await ObjectStorage.EnsureBucketAsync(BucketName.Create(VideosBucket).Value);
        await ObjectStorage.EnsureBucketAsync(DocumentsBucketName);
    }

    public async Task ResetAsync()
    {
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            FileServiceDbContext dbContext = scope.ServiceProvider.GetRequiredService<FileServiceDbContext>();

            await dbContext.Database.ExecuteSqlRawAsync(
                "TRUNCATE TABLE \"files\".\"media_storage_objects\", \"files\".\"media_assets\" CASCADE;");
        }

        await CleanupBucketAsync(PicturesBucket);
        await CleanupBucketAsync(VideosBucket);
        await CleanupBucketAsync(DocumentsBucket);
    }

    public async Task DisposeAsync()
    {
        ApiClient.Dispose();
        StorageClient.Dispose();
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
        await _minio.DisposeAsync();
    }

    private async Task CleanupBucketAsync(string bucketName)
    {
        try
        {
            ListMultipartUploadsResponse uploads = await StorageClient.ListMultipartUploadsAsync(
                new ListMultipartUploadsRequest { BucketName = bucketName });

            foreach (MultipartUpload upload in uploads.MultipartUploads ?? [])
            {
                await StorageClient.AbortMultipartUploadAsync(new AbortMultipartUploadRequest
                {
                    BucketName = bucketName,
                    Key = upload.Key,
                    UploadId = upload.UploadId,
                });
            }

            string? continuationToken = null;

            do
            {
                ListObjectsV2Response objects = await StorageClient.ListObjectsV2Async(
                    new ListObjectsV2Request
                    {
                        BucketName = bucketName,
                        ContinuationToken = continuationToken,
                    });

                foreach (S3Object entry in objects.S3Objects ?? [])
                {
                    await StorageClient.DeleteObjectAsync(new DeleteObjectRequest
                    {
                        BucketName = bucketName,
                        Key = entry.Key,
                    });
                }

                continuationToken = objects.IsTruncated == true
                    ? objects.NextContinuationToken
                    : null;
            }
            while (continuationToken is not null);
        }
        catch (AmazonS3Exception exception) when (string.Equals(exception.ErrorCode, "NoSuchBucket", StringComparison.Ordinal))
        {
            // Bucket удалён или ещё не создан: очистка не требуется.
        }
    }

    private static async Task<IContainer> StartMinioAsync()
    {
        IContainer minio = new ContainerBuilder(MinioImage)
            .WithPortBinding(MinioPort, true)
            .WithEnvironment("MINIO_ROOT_USER", MinioAccessKey)
            .WithEnvironment("MINIO_ROOT_PASSWORD", MinioSecretKey)
            .WithCommand("server", "/data")
            .WithWaitStrategy(
                Wait.ForUnixContainer()
                    .UntilHttpRequestIsSucceeded(request => request
                        .ForPort(MinioPort)
                        .ForPath("/minio/health/live")))
            .Build();

        await minio.StartAsync();

        return minio;
    }

    private static async Task<IContainer> StartPostgresAsync()
    {
        IContainer postgres = new ContainerBuilder(PostgresImage)
            .WithPortBinding(PostgresPort, true)
            .WithEnvironment("POSTGRES_DB", "fileservice")
            .WithEnvironment("POSTGRES_USER", "postgres")
            .WithEnvironment("POSTGRES_PASSWORD", "postgres")
            .WithWaitStrategy(
                Wait.ForUnixContainer()
                    .UntilCommandIsCompleted("pg_isready", "-U", "postgres", "-d", "fileservice", "-h", "127.0.0.1"))
            .Build();

        await postgres.StartAsync();

        return postgres;
    }

    private IReadOnlyDictionary<string, string> CreateSettings(string connectionString) =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ConnectionStrings:FileService"] = connectionString,
            ["S3Options:Endpoint"] = InternalEndpoint,
            ["S3Options:PublicEndpoint"] = PublicEndpoint,
            ["S3Options:AccessKey"] = MinioAccessKey,
            ["S3Options:SecretKey"] = MinioSecretKey,
            ["S3Options:Region"] = "us-east-1",
            ["S3Options:UseSsl"] = "false",
            ["S3Options:ForcePathStyle"] = "true",
            ["S3Options:HealthCheckTimeoutSeconds"] = "5",
            ["S3Options:RequestTimeoutSeconds"] = "30",
            ["Storage:PicturesBucket"] = PicturesBucket,
            ["Storage:VideosBucket"] = VideosBucket,
            ["Storage:DocumentsBucket"] = DocumentsBucket,
            ["Storage:UploadUrlLifetimeMinutes"] = "15",
            ["Storage:DownloadUrlLifetimeMinutes"] = "15",
            ["Storage:MultipartPartUrlLifetimeMinutes"] = "60",
            ["FileService:Media:TemporaryLifetimeHours"] = "24",
        };

    private static AmazonS3Config CreateS3Config(string endpoint) =>
        new()
        {
            ServiceURL = endpoint,
            AuthenticationRegion = "us-east-1",
            ForcePathStyle = true,
            UseHttp = true,
        };

    private static string GetEndpoint(IContainer container, int containerPort) =>
        $"http://{container.Hostname}:{container.GetMappedPublicPort(containerPort)}";

    private static string GetPublicEndpoint(IContainer container, int containerPort)
    {
        int port = container.GetMappedPublicPort(containerPort);

        return string.Equals(container.Hostname, "localhost", StringComparison.OrdinalIgnoreCase)
            ? $"http://127.0.0.1:{port}"
            : $"http://localhost:{port}";
    }
}
