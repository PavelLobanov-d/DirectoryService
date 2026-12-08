using System.Net;
using System.Text;
using System.Text.Json;
using FileService.Client;
using FileService.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FileService.UnitTests.Client;

public sealed class FileServiceClientResilienceTests
{
    [Fact]
    public async Task Retry_DoesNotRetryNotFound()
    {
        var handler = new CountingHandler(_ => JsonResponse(
            HttpStatusCode.NotFound,
            ErrorEnvelope(FileServiceErrorType.NotFound, FileServiceErrorCodes.AssetNotFound)));

        await using ServiceProvider provider = CreateProvider(handler);
        IFileServiceClient client = provider.GetRequiredService<IFileServiceClient>();

        FileServiceResult<FileDescriptor> result = await client.GetFileAsync(Guid.CreateVersion7());

        Assert.False(result.IsSuccess);
        Assert.Equal(1, handler.Calls);
        Assert.Equal(FileServiceErrorKind.NotFound, result.Error!.Kind);
        Assert.False(result.Error.IsTransient);
    }

    [Fact]
    public async Task Retry_DoesNotRetryValidation()
    {
        var handler = new CountingHandler(_ => JsonResponse(
            HttpStatusCode.BadRequest,
            ErrorEnvelope(FileServiceErrorType.Validation, "media.policy.size_exceeded")));

        await using ServiceProvider provider = CreateProvider(handler);
        IFileServiceClient client = provider.GetRequiredService<IFileServiceClient>();

        FileServiceResult<FileDescriptor> result = await client.GetFileAsync(Guid.CreateVersion7());

        Assert.False(result.IsSuccess);
        Assert.Equal(1, handler.Calls);
        Assert.Equal(FileServiceErrorKind.Validation, result.Error!.Kind);
        Assert.False(result.Error.IsTransient);
    }

    [Fact]
    public async Task Retry_RetriesTransientServerError()
    {
        var handler = new CountingHandler(call => call <= 2
            ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            : JsonResponse(HttpStatusCode.OK, SuccessEnvelope()));

        await using ServiceProvider provider = CreateProvider(handler);
        IFileServiceClient client = provider.GetRequiredService<IFileServiceClient>();

        FileServiceResult<FileDescriptor> result = await client.GetFileAsync(Guid.CreateVersion7());

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(3, handler.Calls);
        Assert.Equal(FileStatuses.Ready, result.Value.Status);
    }

    private static ServiceProvider CreateProvider(CountingHandler handler)
    {
        var services = new ServiceCollection();

        services
            .AddFileServiceClient(options =>
            {
                options.BaseUrl = "http://file-service.test";
                options.Timeout = TimeSpan.FromSeconds(5);
                options.RetryCount = 2;
                options.RetryBaseDelay = TimeSpan.FromMilliseconds(1);
                options.CircuitBreakerMinimumThroughput = 100;
            })
            .ConfigurePrimaryHttpMessageHandler(() => handler);

        return services.BuildServiceProvider();
    }

    private static FileServiceEnvelope<FileDescriptor> ErrorEnvelope(
        FileServiceErrorType type,
        string code) =>
        new(
            Result: null,
            Errors:
            [
                new FileServiceErrorPayload(
                    code,
                    "Test error",
                    type,
                    InvalidField: null,
                    InvalidGuid: null),
            ],
            IsError: true,
            TimeGenerated: DateTime.UtcNow);

    private static FileServiceEnvelope<FileDescriptor> SuccessEnvelope() =>
        new(
            Result: new FileDescriptor(
                Guid.CreateVersion7(),
                "file.txt",
                FileStatuses.Ready,
                "text/plain",
                10,
                "Attachment",
                IsTemporary: true,
                TargetEntityType: null,
                TargetEntityId: null,
                CreatedAtUtc: DateTime.UtcNow,
                DownloadUrl: "http://storage.local/file",
                Method: "GET",
                ExpiresAtUtc: DateTime.UtcNow.AddMinutes(5)),
            Errors: null,
            IsError: false,
            TimeGenerated: DateTime.UtcNow);

    private static HttpResponseMessage JsonResponse<T>(
        HttpStatusCode statusCode,
        T value) =>
        new(statusCode)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(value, FileServiceJson.Default),
                Encoding.UTF8,
                "application/json"),
        };

    private sealed class CountingHandler : HttpMessageHandler
    {
        private readonly Func<int, HttpResponseMessage> _responseFactory;

        public CountingHandler(Func<int, HttpResponseMessage> responseFactory)
        {
            _responseFactory = responseFactory;
        }

        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(_responseFactory(Calls));
        }
    }
}
