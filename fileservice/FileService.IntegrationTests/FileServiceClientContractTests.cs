using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FileService.Client;
using FileService.Contracts;
using FileService.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FileService.IntegrationTests;

#pragma warning disable MA0004

[Collection(FileServiceTestCollection.Name)]
public sealed class FileServiceClientContractTests : IAsyncLifetime
{
    private readonly FileServiceTestFixture _fixture;
    private readonly HttpClient _storageClient = new()
    {
        Timeout = TimeSpan.FromSeconds(30),
    };

    public FileServiceClientContractTests(FileServiceTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetAsync();

    public Task DisposeAsync()
    {
        _storageClient.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Client_ReturnsMetadataContentUrlAndStateForReadyFile()
    {
        Guid fileId = await CreateReadyFileAsync("contract client payload");

        await using ServiceProvider provider = CreateProvider(_fixture.ApiClient.BaseAddress!);
        IFileServiceClient client = provider.GetRequiredService<IFileServiceClient>();

        FileServiceResult<FileMetadata> metadata = await client.GetMetadataAsync(fileId);

        Assert.True(metadata.IsSuccess, metadata.Error?.Message);
        Assert.Equal(fileId, metadata.Value.FileId);
        Assert.Equal(FileStatuses.Ready, metadata.Value.Status);
        Assert.Equal("contract.txt", metadata.Value.FileName);
        Assert.Equal("text/plain", metadata.Value.ContentType);

        FileServiceResult<FileContentUrl> contentUrl = await client.GetContentUrlAsync(fileId);

        Assert.True(contentUrl.IsSuccess, contentUrl.Error?.Message);
        Assert.Equal(fileId, contentUrl.Value.FileId);
        Assert.StartsWith("http", contentUrl.Value.Url, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("GET", contentUrl.Value.Method);

        FileServiceResult<FileState> state = await client.GetStateAsync(fileId);

        Assert.True(state.IsSuccess, state.Error?.Message);
        Assert.True(state.Value.IsReady);
        Assert.True(state.Value.HasContentUrl);
    }

    [Fact]
    public async Task Client_DoesNotRetryOrHideDomainError()
    {
        await using ServiceProvider provider = CreateProvider(_fixture.ApiClient.BaseAddress!);
        IFileServiceClient client = provider.GetRequiredService<IFileServiceClient>();

        FileServiceResult<FileDescriptor> result = await client.GetFileAsync(Guid.CreateVersion7());

        Assert.False(result.IsSuccess);
        Assert.NotNull(result.Error);
        Assert.Equal(FileServiceErrorKind.NotFound, result.Error.Kind);
        Assert.Equal(FileServiceErrorCodes.AssetNotFound, result.Error.Code);
        Assert.False(result.Error.IsTransient);
    }

    [Fact]
    public async Task Client_ReturnsConflictForFileWithoutContentUrl()
    {
        Guid fileId = await CreatePendingFileAsync();

        await using ServiceProvider provider = CreateProvider(_fixture.ApiClient.BaseAddress!);
        IFileServiceClient client = provider.GetRequiredService<IFileServiceClient>();

        FileServiceResult<FileContentUrl> result = await client.GetContentUrlAsync(fileId);

        Assert.False(result.IsSuccess);
        Assert.NotNull(result.Error);
        Assert.Equal(FileServiceErrorKind.Conflict, result.Error.Kind);
        Assert.Equal(FileServiceErrorCodes.DownloadNotReady, result.Error.Code);
        Assert.False(result.Error.IsTransient);
    }

    [Fact]
    public async Task Client_MapsUnavailableServiceToTransientNetworkError()
    {
        var services = new ServiceCollection();
        services.AddFileServiceClient(options =>
        {
            options.BaseUrl = "http://file-service.invalid";
            options.Timeout = TimeSpan.FromSeconds(2);
            options.RetryCount = 0;
        });

        await using ServiceProvider provider = services.BuildServiceProvider();
        IFileServiceClient client = provider.GetRequiredService<IFileServiceClient>();

        FileServiceResult<FileDescriptor> result = await client.GetFileAsync(Guid.CreateVersion7());

        Assert.False(result.IsSuccess);
        Assert.NotNull(result.Error);
        Assert.Equal(FileServiceErrorKind.Network, result.Error.Kind);
        Assert.True(result.Error.IsTransient);
    }

    private ServiceProvider CreateProvider(Uri baseAddress)
    {
        var services = new ServiceCollection();
        services.AddFileServiceClient(options =>
            {
                options.BaseUrl = baseAddress.ToString();
                options.Timeout = TimeSpan.FromSeconds(10);
                options.RetryCount = 0;
            })
            .ConfigurePrimaryHttpMessageHandler(() => _fixture.CreateServerHandler());

        return services.BuildServiceProvider();
    }

    private async Task<Guid> CreateReadyFileAsync(string payloadText)
    {
        byte[] payload = Encoding.UTF8.GetBytes(payloadText);

        (HttpResponseMessage Response, JsonDocument Document) initiation =
            await InitiateInternalAsync(payload.Length);

        using HttpResponseMessage initiateResponse = initiation.Response;
        using JsonDocument document = initiation.Document;

        JsonElement result = document.RootElement.GetProperty("result");
        Guid fileId = result.GetProperty("fileId").GetGuid();
        string uploadUrl = result.GetProperty("uploadUrl").GetString()!;

        using var content = new ByteArrayContent(payload);
        content.Headers.ContentType = new MediaTypeHeaderValue("text/plain");

        using HttpResponseMessage upload = await _storageClient.PutAsync(uploadUrl, content);
        Assert.True(upload.IsSuccessStatusCode, await upload.Content.ReadAsStringAsync());

        using HttpResponseMessage completion = await _fixture.ApiClient
            .PostAsync($"api/files/{fileId}/complete", content: null);

        Assert.True(completion.IsSuccessStatusCode, await completion.Content.ReadAsStringAsync());

        return fileId;
    }

    private async Task<Guid> CreatePendingFileAsync()
    {
        (HttpResponseMessage Response, JsonDocument Document) initiation = await InitiateInternalAsync(32);

        using HttpResponseMessage response = initiation.Response;
        using JsonDocument document = initiation.Document;

        return document.RootElement.GetProperty("result").GetProperty("fileId").GetGuid();
    }

    private async Task<(HttpResponseMessage Response, JsonDocument Document)> InitiateInternalAsync(long sizeBytes)
    {
        var request = new
        {
            fileName = "contract.txt",
            contentType = "text/plain",
            sizeBytes,
            purpose = "Attachment",
            uploadedBy = Guid.CreateVersion7(),
            isTemporary = true,
        };

        HttpResponseMessage response = await _fixture.ApiClient.PostAsJsonAsync("api/files/upload", request);

        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());

        string body = await response.Content.ReadAsStringAsync();

        return (response, JsonDocument.Parse(body));
    }
}
