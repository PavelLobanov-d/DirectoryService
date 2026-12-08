using System.Net.Http.Headers;
using System.Text;
using Amazon.Runtime;
using Amazon.S3;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using FileService.Core.Storage;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;
using FileService.Infrastructure.S3;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace FileService.IntegrationTests;

public sealed class S3ObjectStorageTests : IAsyncLifetime
{
    private const string MinioImage = "pgsty/silo:RELEASE.2026-11-12T00-00-00Z";
    private const string AccessKey = "minioadmin";
    private const string SecretKey = "change-me-minio";
    private const int MinioPort = 9000;

    private readonly HttpClient _httpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(30),
    };

    private IContainer _minio = null!;
    private IAmazonS3 _s3Client = null!;
    private IObjectStorage _storage = null!;
    private BucketName _bucket = null!;

    public async Task InitializeAsync()
    {
        _minio = new ContainerBuilder(MinioImage)
            .WithPortBinding(MinioPort, true)
            .WithEnvironment("MINIO_ROOT_USER", AccessKey)
            .WithEnvironment("MINIO_ROOT_PASSWORD", SecretKey)
            .WithCommand("server", "/data")
            .WithWaitStrategy(
                Wait.ForUnixContainer()
                    .UntilHttpRequestIsSucceeded(request => request
                        .ForPort(MinioPort)
                        .ForPath("/minio/health/live")))
            .Build();

        await _minio.StartAsync().ConfigureAwait(false);

        string endpoint = $"http://{_minio.Hostname}:{_minio.GetMappedPublicPort(MinioPort)}";

        var s3Options = new S3Options
        {
            Endpoint = endpoint,
            AccessKey = AccessKey,
            SecretKey = SecretKey,
            Region = "us-east-1",
            UseSsl = false,
            ForcePathStyle = true,
        };

        var storageOptions = new ObjectStorageOptions
        {
            PicturesBucket = "pictures",
            VideosBucket = "videos",
            DocumentsBucket = "documents",
        };

        var config = new AmazonS3Config
        {
            ServiceURL = endpoint,
            AuthenticationRegion = "us-east-1",
            ForcePathStyle = true,
            UseHttp = true,
        };

        _s3Client = new AmazonS3Client(new BasicAWSCredentials(AccessKey, SecretKey), config);
        _storage = new S3ObjectStorage(
            new S3ClientSet(_s3Client, _s3Client),
            Options.Create(s3Options),
            Options.Create(storageOptions),
            NullLogger<S3ObjectStorage>.Instance);

        _bucket = BucketName.Create($"it-{Guid.NewGuid():N}"[..23]).Value;
    }

    public async Task DisposeAsync()
    {
        _httpClient.Dispose();
        _s3Client.Dispose();
        await _minio.DisposeAsync().ConfigureAwait(false);
    }

    [Fact]
    public async Task EnsureBucket_IsIdempotent()
    {
        var first = await _storage.EnsureBucketAsync(_bucket);
        var second = await _storage.EnsureBucketAsync(_bucket);

        Assert.True(first.IsSuccess, first.IsFailure ? first.Error.Message : null);
        Assert.True(second.IsSuccess);
    }

    [Fact]
    public async Task FullFlow_UploadMetadataDownloadDelete()
    {
        Assert.True((await _storage.EnsureBucketAsync(_bucket)).IsSuccess);

        byte[] payload = Encoding.UTF8.GetBytes("File Service integration test payload.");
        MediaAsset asset = CreateAsset(payload.Length);
        StorageKey key = StorageKeyFactory.Create(asset).Value;

        var uploadUrl = await _storage.GenerateUploadUrlAsync(_bucket, key, asset.ContentType);

        Assert.True(uploadUrl.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(uploadUrl.Value.Url));

        using (var content = new ByteArrayContent(payload))
        {
            content.Headers.ContentType = new MediaTypeHeaderValue(asset.ContentType.Value);

            using HttpResponseMessage response = await _httpClient.PutAsync(uploadUrl.Value.Url, content);
            string body = await response.Content.ReadAsStringAsync();

            Assert.True(response.IsSuccessStatusCode, body);
        }

        var metadata = await _storage.GetObjectMetadataAsync(_bucket, key);

        Assert.True(metadata.IsSuccess);
        Assert.Equal(payload.Length, metadata.Value.SizeBytes);
        Assert.Equal(asset.ContentType.Value, metadata.Value.ContentType.Value);
        Assert.False(string.IsNullOrWhiteSpace(metadata.Value.ETag));

        var downloadUrl = await _storage.GenerateDownloadUrlAsync(_bucket, key);

        Assert.True(downloadUrl.IsSuccess);

        byte[] downloaded = await _httpClient.GetByteArrayAsync(downloadUrl.Value.Url);

        Assert.Equal(payload, downloaded);

        Assert.True((await _storage.DeleteObjectAsync(_bucket, key)).IsSuccess);
        Assert.True((await _storage.DeleteObjectAsync(_bucket, key)).IsSuccess);

        var afterDelete = await _storage.GetObjectMetadataAsync(_bucket, key);

        Assert.True(afterDelete.IsFailure);
        Assert.Equal("storage.object.not_found", afterDelete.Error.Code);
    }

    [Fact]
    public async Task UploadUrl_RejectsDifferentContentType()
    {
        Assert.True((await _storage.EnsureBucketAsync(_bucket)).IsSuccess);

        byte[] payload = new byte[32];
        MediaAsset asset = CreateAsset(payload.Length);
        StorageKey key = StorageKeyFactory.Create(asset).Value;

        var uploadUrl = await _storage.GenerateUploadUrlAsync(_bucket, key, asset.ContentType);

        Assert.True(uploadUrl.IsSuccess);

        using var content = new ByteArrayContent(payload);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");

        using HttpResponseMessage response = await _httpClient.PutAsync(uploadUrl.Value.Url, content);

        Assert.False(response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task PresignedUrl_UsesPublicEndpointAndRemainsValid()
    {
        int port = _minio.GetMappedPublicPort(MinioPort);
        string internalEndpoint = $"http://{_minio.Hostname}:{port}";
        string publicEndpoint = internalEndpoint.Contains("localhost", StringComparison.OrdinalIgnoreCase)
            ? $"http://127.0.0.1:{port}"
            : $"http://localhost:{port}";

        var s3Options = new S3Options
        {
            Endpoint = internalEndpoint,
            PublicEndpoint = publicEndpoint,
            AccessKey = AccessKey,
            SecretKey = SecretKey,
            Region = "us-east-1",
            UseSsl = false,
            ForcePathStyle = true,
        };

        var storageOptions = new ObjectStorageOptions
        {
            PicturesBucket = "pictures",
            VideosBucket = "videos",
            DocumentsBucket = "documents",
        };

        using var internalClient = new AmazonS3Client(
            new BasicAWSCredentials(AccessKey, SecretKey),
            CreateConfig(internalEndpoint));
        using var publicClient = new AmazonS3Client(
            new BasicAWSCredentials(AccessKey, SecretKey),
            CreateConfig(publicEndpoint));

        var storage = new S3ObjectStorage(
            new S3ClientSet(internalClient, publicClient),
            Options.Create(s3Options),
            Options.Create(storageOptions),
            NullLogger<S3ObjectStorage>.Instance);

        Assert.True((await storage.EnsureBucketAsync(_bucket)).IsSuccess);

        byte[] payload = Encoding.UTF8.GetBytes("public endpoint payload");
        MediaAsset asset = CreateAsset(payload.Length);
        StorageKey key = StorageKeyFactory.Create(asset).Value;

        var uploadUrl = await storage.GenerateUploadUrlAsync(_bucket, key, asset.ContentType);

        Assert.True(uploadUrl.IsSuccess);
        Assert.StartsWith(publicEndpoint, uploadUrl.Value.Url, StringComparison.Ordinal);

        using var content = new ByteArrayContent(payload);
        content.Headers.ContentType = new MediaTypeHeaderValue(asset.ContentType.Value);

        using HttpResponseMessage response = await _httpClient.PutAsync(uploadUrl.Value.Url, content);
        string body = await response.Content.ReadAsStringAsync();

        Assert.True(response.IsSuccessStatusCode, body);
    }

    private static AmazonS3Config CreateConfig(string endpoint) =>
        new()
        {
            ServiceURL = endpoint,
            AuthenticationRegion = "us-east-1",
            ForcePathStyle = true,
            UseHttp = true,
        };

    private static MediaAsset CreateAsset(int sizeBytes) =>
        MediaAsset.Create(
            MediaPurpose.Attachment,
            FileName.Create("integration-test.txt").Value,
            MimeType.Create("text/plain").Value,
            MediaSize.Create(sizeBytes).Value,
            UploaderId.Create(Guid.CreateVersion7()).Value,
            target: null,
            isTemporary: true,
            TimeSpan.FromHours(1),
            DateTime.UtcNow).Value;
}
