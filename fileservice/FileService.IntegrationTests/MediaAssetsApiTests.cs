using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Amazon.Runtime;
using Amazon.S3;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using FileService.Infrastructure.Postgres.Database;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FileService.IntegrationTests;

#pragma warning disable MA0004

public sealed class MediaAssetsApiTests : IAsyncLifetime
{
    private const string MinioImage = "pgsty/silo:RELEASE.2026-11-12T00-00-00Z";
    private const string PostgresImage = "postgres:14.23";
    private const string MinioAccessKey = "minioadmin";
    private const string MinioSecretKey = "change-me-minio";

    private readonly HttpClient _storageClient = new()
    {
        Timeout = TimeSpan.FromSeconds(30),
    };

    private IContainer _minio = null!;
    private IContainer _postgres = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _apiClient = null!;
    private IAmazonS3 _s3Client = null!;

    public async Task InitializeAsync()
    {
        _minio = await StartMinioAsync();
        _postgres = await StartPostgresAsync();

        string minioEndpoint = GetEndpoint(_minio, 9000);
        string connectionString =
            $"Host={_postgres.Hostname};Port={_postgres.GetMappedPublicPort(5432)};" +
            "Database=fileservice;Username=postgres;Password=postgres";

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.UseSetting("ConnectionStrings:FileService", connectionString);
                builder.UseSetting("S3Options:Endpoint", minioEndpoint);
                builder.UseSetting("S3Options:PublicEndpoint", minioEndpoint);
                builder.UseSetting("S3Options:AccessKey", MinioAccessKey);
                builder.UseSetting("S3Options:SecretKey", MinioSecretKey);
                builder.UseSetting("S3Options:UseSsl", "false");
                builder.UseSetting("S3Options:ForcePathStyle", "true");
                builder.UseSetting("S3Options:Region", "us-east-1");
            });

        _apiClient = _factory.CreateClient();

        _s3Client = new AmazonS3Client(
            new BasicAWSCredentials(MinioAccessKey, MinioSecretKey),
            new AmazonS3Config
            {
                ServiceURL = minioEndpoint,
                AuthenticationRegion = "us-east-1",
                ForcePathStyle = true,
                UseHttp = true,
            });

        using IServiceScope scope = _factory.Services.CreateScope();
        FileServiceDbContext dbContext = scope.ServiceProvider.GetRequiredService<FileServiceDbContext>();
        await dbContext.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        _storageClient.Dispose();
        _apiClient.Dispose();
        _s3Client.Dispose();
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
        await _minio.DisposeAsync();
    }

    [Fact]
    public async Task FullFlow_InitiateUploadCompleteAndDownload()
    {
        byte[] payload = Encoding.UTF8.GetBytes("small file payload");

        UploadTicket ticket = await InitiateUploadAsync(payload.Length);

        Assert.Equal("PUT", ticket.Method);
        Assert.True(ticket.Headers.ContainsKey("Content-Type"));

        await UploadAsync(ticket, payload, ticket.Headers["Content-Type"]);

        using ApiResponse completion = await CompleteAsync(ticket.FileId);

        Assert.Equal(HttpStatusCode.OK, completion.Status);

        JsonElement storage = completion.Body.GetProperty("result");

        Assert.Equal("Ready", storage.GetProperty("status").GetString());
        Assert.Equal(payload.Length, storage.GetProperty("sizeBytes").GetInt64());
        Assert.Equal("text/plain", storage.GetProperty("contentType").GetString());
        Assert.False(string.IsNullOrWhiteSpace(storage.GetProperty("storageKey").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(GetProperty(storage, "etag").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(storage.GetProperty("checksumSha256").GetString()));

        using ApiResponse file = await GetAsync($"/api/files/{ticket.FileId}");

        Assert.Equal(HttpStatusCode.OK, file.Status);

        JsonElement fileResult = file.Body.GetProperty("result");
        string downloadUrl = fileResult.GetProperty("downloadUrl").GetString()!;

        Assert.Equal("GET", fileResult.GetProperty("method").GetString());
        Assert.Equal(payload.Length, fileResult.GetProperty("sizeBytes").GetInt64());
        Assert.Equal("Attachment", fileResult.GetProperty("purpose").GetString());
        Assert.True(fileResult.GetProperty("isTemporary").GetBoolean());
        Assert.Equal(JsonValueKind.Null, fileResult.GetProperty("targetEntityType").ValueKind);
        Assert.Equal(JsonValueKind.Null, fileResult.GetProperty("targetEntityId").ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(fileResult.GetProperty("createdAtUtc").GetString()));

        byte[] downloaded = await _storageClient.GetByteArrayAsync(downloadUrl);

        Assert.Equal(payload, downloaded);
    }

    [Fact]
    public async Task CompleteWithoutUpload_ReturnsNotFound()
    {
        UploadTicket ticket = await InitiateUploadAsync(64);

        using ApiResponse completion = await CompleteAsync(ticket.FileId);

        Assert.Equal(HttpStatusCode.NotFound, completion.Status);
        Assert.Equal("media.completion.upload_not_found", FirstErrorCode(completion.Body));
    }

    [Fact]
    public async Task RepeatedCompletion_ReturnsConflict()
    {
        byte[] payload = Encoding.UTF8.GetBytes("repeat");

        UploadTicket ticket = await InitiateUploadAsync(payload.Length);
        await UploadAsync(ticket, payload, ticket.Headers["Content-Type"]);
        await CompleteAsync(ticket.FileId);

        using ApiResponse repeated = await CompleteAsync(ticket.FileId);

        Assert.Equal(HttpStatusCode.Conflict, repeated.Status);
        Assert.Equal("media.completion.already_completed", FirstErrorCode(repeated.Body));
    }

    [Fact]
    public async Task CompleteWithDifferentSize_ReturnsDomainError()
    {
        UploadTicket ticket = await InitiateUploadAsync(64);

        await UploadAsync(ticket, Encoding.UTF8.GetBytes("short"), ticket.Headers["Content-Type"]);

        using ApiResponse completion = await CompleteAsync(ticket.FileId);

        Assert.Equal(HttpStatusCode.BadRequest, completion.Status);
        Assert.Equal("media.storage.size_mismatch", FirstErrorCode(completion.Body));
    }

    [Fact]
    public async Task GetFile_ReturnsMetadataWithoutUrlBeforeCompletion()
    {
        UploadTicket ticket = await InitiateUploadAsync(32);

        using ApiResponse file = await GetAsync($"/api/files/{ticket.FileId}");

        Assert.Equal(HttpStatusCode.OK, file.Status);

        JsonElement result = file.Body.GetProperty("result");

        Assert.Equal("PendingUpload", result.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, result.GetProperty("downloadUrl").ValueKind);
        Assert.Equal(JsonValueKind.Null, result.GetProperty("method").ValueKind);
        Assert.Equal(JsonValueKind.Null, result.GetProperty("expiresAtUtc").ValueKind);
    }

    [Fact]
    public async Task CancelPendingUpload_BeforeUpload_DeletesAsset()
    {
        UploadTicket ticket = await InitiateUploadAsync(32);

        using ApiResponse cancel = await CancelAsync(ticket.FileId);

        Assert.Equal(HttpStatusCode.OK, cancel.Status);
        Assert.Equal("Deleted", cancel.Body.GetProperty("result").GetProperty("status").GetString());

        using ApiResponse file = await GetAsync($"/api/files/{ticket.FileId}");

        Assert.Equal(HttpStatusCode.NotFound, file.Status);
        Assert.Equal("media.not_found", FirstErrorCode(file.Body));
    }

    [Fact]
    public async Task CancelUpload_AfterUpload_CleansObjectAndDeletesAsset()
    {
        byte[] payload = Encoding.UTF8.GetBytes("cancel after upload");

        UploadTicket ticket = await InitiateUploadAsync(payload.Length);
        await UploadAsync(ticket, payload, ticket.Headers["Content-Type"]);

        (string bucket, string key) = ParseStorageLocation(ticket.UploadUrl);

        Assert.True(await ObjectExistsAsync(bucket, key));

        using ApiResponse cancel = await CancelAsync(ticket.FileId);

        Assert.Equal(HttpStatusCode.OK, cancel.Status);
        Assert.Equal("Deleted", cancel.Body.GetProperty("result").GetProperty("status").GetString());
        Assert.False(await ObjectExistsAsync(bucket, key));

        using ApiResponse file = await GetAsync($"/api/files/{ticket.FileId}");

        Assert.Equal(HttpStatusCode.NotFound, file.Status);
    }

    [Fact]
    public async Task DeleteReadyFile_CleansObjectAndIsIdempotent()
    {
        byte[] payload = Encoding.UTF8.GetBytes("delete ready file");

        UploadTicket ticket = await UploadAndCompleteAsync(payload);
        (string bucket, string key) = ParseStorageLocation(ticket.UploadUrl);

        Assert.True(await ObjectExistsAsync(bucket, key));

        using ApiResponse first = await DeleteAsync(ticket.FileId);

        Assert.Equal(HttpStatusCode.OK, first.Status);
        Assert.Equal("Deleted", first.Body.GetProperty("result").GetProperty("status").GetString());
        Assert.False(await ObjectExistsAsync(bucket, key));

        using ApiResponse second = await DeleteAsync(ticket.FileId);

        Assert.Equal(HttpStatusCode.OK, second.Status);
        Assert.Equal("Deleted", second.Body.GetProperty("result").GetProperty("status").GetString());

        using ApiResponse file = await GetAsync($"/api/files/{ticket.FileId}");

        Assert.Equal(HttpStatusCode.NotFound, file.Status);
    }

    [Fact]
    public async Task ListByTarget_ReturnsOnlyReadyFilesWithUrl()
    {
        Guid targetId = Guid.CreateVersion7();
        byte[] payload = Encoding.UTF8.GetBytes("target file");

        UploadTicket ready = await UploadAndCompleteAsync(
            payload,
            targetEntityId: targetId,
            targetEntityType: "course",
            isTemporary: false);

        await InitiateUploadAsync(
            payload.Length,
            targetEntityId: targetId,
            targetEntityType: "course",
            isTemporary: false);

        using ApiResponse list = await GetAsync(
            $"/api/files?targetEntityType=course&targetEntityId={targetId}");

        Assert.Equal(HttpStatusCode.OK, list.Status);

        JsonElement items = list.Body.GetProperty("result");

        Assert.Equal(JsonValueKind.Array, items.ValueKind);
        Assert.Equal(1, items.GetArrayLength());

        JsonElement item = items[0];

        Assert.Equal(ready.FileId, item.GetProperty("fileId").GetGuid());
        Assert.Equal("Ready", item.GetProperty("status").GetString());
        Assert.Equal("course", item.GetProperty("targetEntityType").GetString());
        Assert.Equal(targetId, item.GetProperty("targetEntityId").GetGuid());
        Assert.False(item.GetProperty("isTemporary").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("downloadUrl").GetString()));
    }

    [Fact]
    public async Task ListByTarget_ExcludesDeletedFiles()
    {
        Guid targetId = Guid.CreateVersion7();
        byte[] payload = Encoding.UTF8.GetBytes("deleted from list");

        UploadTicket ticket = await UploadAndCompleteAsync(
            payload,
            targetEntityId: targetId,
            targetEntityType: "course",
            isTemporary: false);

        await DeleteAsync(ticket.FileId);

        using ApiResponse list = await GetAsync(
            $"/api/files?targetEntityType=course&targetEntityId={targetId}");

        Assert.Equal(HttpStatusCode.OK, list.Status);
        Assert.Equal(0, list.Body.GetProperty("result").GetArrayLength());
    }

    [Fact]
    public async Task ListByTarget_RequiresBothParameters()
    {
        using ApiResponse list = await GetAsync("/api/files?targetEntityType=course");

        Assert.Equal(HttpStatusCode.BadRequest, list.Status);
        Assert.Equal("media.target.invalid", FirstErrorCode(list.Body));
    }

    [Fact]
    public async Task CompleteUnknownFile_ReturnsNotFound()
    {
        using ApiResponse completion = await CompleteAsync(Guid.CreateVersion7());

        Assert.Equal(HttpStatusCode.NotFound, completion.Status);
        Assert.Equal("media.not_found", FirstErrorCode(completion.Body));
    }

    private async Task<UploadTicket> InitiateUploadAsync(
        long sizeBytes,
        Guid? targetEntityId = null,
        string? targetEntityType = null,
        bool isTemporary = true)
    {
        var request = new
        {
            fileName = "note.txt",
            contentType = "text/plain",
            sizeBytes,
            purpose = "Attachment",
            uploadedBy = Guid.CreateVersion7(),
            targetEntityType,
            targetEntityId,
            isTemporary,
        };

        using HttpResponseMessage response = await _apiClient
            .PostAsJsonAsync("/api/files/upload", request);

        using ApiResponse parsed = await ReadAsync(response);

        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Status {response.StatusCode}: {parsed.Body}");

        JsonElement result = parsed.Body.GetProperty("result");

        return new UploadTicket(
            result.GetProperty("fileId").GetGuid(),
            result.GetProperty("uploadUrl").GetString()!,
            result.GetProperty("method").GetString()!,
            ReadHeaders(result.GetProperty("headers")));
    }

    private async Task<UploadTicket> UploadAndCompleteAsync(
        byte[] payload,
        Guid? targetEntityId = null,
        string? targetEntityType = null,
        bool isTemporary = true)
    {
        UploadTicket ticket = await InitiateUploadAsync(
            payload.Length,
            targetEntityId,
            targetEntityType,
            isTemporary);

        await UploadAsync(ticket, payload, ticket.Headers["Content-Type"]);

        using ApiResponse completion = await CompleteAsync(ticket.FileId);

        Assert.Equal(HttpStatusCode.OK, completion.Status);

        return ticket;
    }

    private async Task UploadAsync(UploadTicket ticket, byte[] payload, string contentType)
    {
        using var content = new ByteArrayContent(payload);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);

        using HttpResponseMessage response = await _storageClient
            .PutAsync(ticket.UploadUrl, content);

        string body = await response.Content.ReadAsStringAsync();

        Assert.True(response.IsSuccessStatusCode, $"Upload failed: {body}");
    }

    private async Task<ApiResponse> CompleteAsync(Guid fileId)
    {
        using HttpResponseMessage response = await _apiClient
            .PostAsync($"/api/files/{fileId}/complete", content: null);

        return await ReadAsync(response);
    }

    private async Task<ApiResponse> CancelAsync(Guid fileId)
    {
        using HttpResponseMessage response = await _apiClient
            .PostAsync($"/api/files/{fileId}/cancel", content: null);

        return await ReadAsync(response);
    }

    private async Task<ApiResponse> DeleteAsync(Guid fileId)
    {
        using HttpResponseMessage response = await _apiClient
            .DeleteAsync($"/api/files/{fileId}");

        return await ReadAsync(response);
    }

    private async Task<bool> ObjectExistsAsync(string bucket, string key)
    {
        try
        {
            await _s3Client.GetObjectMetadataAsync(bucket, key);
            return true;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    private static (string Bucket, string Key) ParseStorageLocation(string uploadUrl)
    {
        string path = new Uri(uploadUrl).AbsolutePath.TrimStart('/');
        int separator = path.IndexOf('/');

        Assert.True(separator > 0, $"Unexpected storage URL: {uploadUrl}");

        return (path[..separator], path[(separator + 1)..]);
    }

    private async Task<ApiResponse> GetAsync(string path)
    {
        using HttpResponseMessage response = await _apiClient
            .GetAsync(path);

        return await ReadAsync(response);
    }

    private static async Task<ApiResponse> ReadAsync(HttpResponseMessage response)
    {
        string body = await response.Content.ReadAsStringAsync();

        return new ApiResponse(response.StatusCode, JsonDocument.Parse(body));
    }

    private static JsonElement GetProperty(JsonElement element, string name)
    {
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                return property.Value;
        }

        throw new KeyNotFoundException($"Property '{name}' was not found.");
    }

    private static string? FirstErrorCode(JsonElement envelope)
    {
        if (!envelope.TryGetProperty("errors", out JsonElement errors) ||
            errors.ValueKind != JsonValueKind.Array ||
            errors.GetArrayLength() == 0)
        {
            return null;
        }

        return errors[0].GetProperty("code").GetString();
    }

    private static Dictionary<string, string> ReadHeaders(JsonElement headers)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (JsonProperty header in headers.EnumerateObject())
        {
            result[header.Name] = header.Value.GetString() ?? string.Empty;
        }

        return result;
    }

    private static async Task<IContainer> StartMinioAsync()
    {
        IContainer minio = new ContainerBuilder(MinioImage)
            .WithPortBinding(9000, true)
            .WithEnvironment("MINIO_ROOT_USER", MinioAccessKey)
            .WithEnvironment("MINIO_ROOT_PASSWORD", MinioSecretKey)
            .WithCommand("server", "/data")
            .WithWaitStrategy(
                Wait.ForUnixContainer()
                    .UntilHttpRequestIsSucceeded(request => request
                        .ForPort(9000)
                        .ForPath("/minio/health/live")))
            .Build();

        await minio.StartAsync();

        return minio;
    }

    private static async Task<IContainer> StartPostgresAsync()
    {
        IContainer postgres = new ContainerBuilder(PostgresImage)
            .WithPortBinding(5432, true)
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

    private static string GetEndpoint(IContainer container, int containerPort) =>
        $"http://{container.Hostname}:{container.GetMappedPublicPort(containerPort)}";

    private sealed record UploadTicket(
        Guid FileId,
        string UploadUrl,
        string Method,
        Dictionary<string, string> Headers);

    private sealed class ApiResponse : IDisposable
    {
        private readonly JsonDocument _document;

        public ApiResponse(HttpStatusCode status, JsonDocument document)
        {
            _document = document;
            Status = status;
        }

        public HttpStatusCode Status { get; }

        public JsonElement Body => _document.RootElement;

        public void Dispose() => _document.Dispose();
    }
}
