using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Timeout;

namespace FileService.Client;

public static class FileServiceClientServiceCollectionExtensions
{
    public static IHttpClientBuilder AddFileServiceClient(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return services.AddFileServiceClient(
            configuration.GetSection(FileServiceClientOptions.SectionName));
    }

    public static IHttpClientBuilder AddFileServiceClient(
        this IServiceCollection services,
        IConfigurationSection section)
    {
        ArgumentNullException.ThrowIfNull(section);

        services.AddOptions<FileServiceClientOptions>()
            .Bind(section)
            .Validate(ValidateOptions, "FileServiceClient options are invalid.")
            .ValidateOnStart();

        return services.AddFileServiceClientCore();
    }

    public static IHttpClientBuilder AddFileServiceClient(
        this IServiceCollection services,
        Action<FileServiceClientOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        services.AddOptions<FileServiceClientOptions>()
            .Configure(configure)
            .Validate(ValidateOptions, "FileServiceClient options are invalid.")
            .ValidateOnStart();

        return services.AddFileServiceClientCore();
    }

    private static IHttpClientBuilder AddFileServiceClientCore(this IServiceCollection services)
    {
        IHttpClientBuilder builder = services
            .AddHttpClient<IFileServiceClient, FileServiceClient>((serviceProvider, httpClient) =>
            {
                FileServiceClientOptions options = serviceProvider
                    .GetRequiredService<IOptions<FileServiceClientOptions>>()
                    .Value;

                httpClient.BaseAddress = new Uri(
                    string.Concat(options.BaseUrl.TrimEnd('/'), "/"),
                    UriKind.Absolute);

                httpClient.Timeout = options.Timeout;
                httpClient.DefaultRequestHeaders.Accept.Add(
                    new MediaTypeWithQualityHeaderValue("application/json"));
            });

        builder.AddResilienceHandler("file-service", (resilienceBuilder, context) =>
        {
            FileServiceClientOptions options = context.ServiceProvider
                .GetRequiredService<IOptions<FileServiceClientOptions>>()
                .Value;

            ConfigureResilience(resilienceBuilder, options);
        });

        return builder;
    }

    private static void ConfigureResilience(
        ResiliencePipelineBuilder<HttpResponseMessage> builder,
        FileServiceClientOptions options)
    {
        if (options.RetryCount > 0)
        {
            builder.AddRetry(new HttpRetryStrategyOptions
            {
                MaxRetryAttempts = options.RetryCount,
                Delay = options.RetryBaseDelay,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = args => ValueTask.FromResult(IsTransient(args.Outcome)),
            });
        }

        builder.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
        {
            FailureRatio = options.CircuitBreakerFailureRatio,
            SamplingDuration = TimeSpan.FromSeconds(30),
            MinimumThroughput = options.CircuitBreakerMinimumThroughput,
            BreakDuration = options.CircuitBreakerBreakDuration,
            ShouldHandle = args => ValueTask.FromResult(IsTransient(args.Outcome)),
        });
    }

    private static bool IsTransient(Outcome<HttpResponseMessage> outcome)
    {
        if (outcome.Exception is HttpRequestException or TimeoutRejectedException)
            return true;

        if (outcome.Exception is not null)
            return false;

        if (outcome.Result is null)
            return false;

        HttpStatusCode statusCode = outcome.Result.StatusCode;

        return statusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests ||
               (int)statusCode >= 500;
    }

    private static bool ValidateOptions(FileServiceClientOptions options) =>
        Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out _) &&
        options.Timeout > TimeSpan.Zero &&
        options.RetryCount >= 0 &&
        options.RetryBaseDelay >= TimeSpan.Zero &&
        options.CircuitBreakerFailureRatio is > 0 and <= 1 &&
        options.CircuitBreakerMinimumThroughput > 0 &&
        options.CircuitBreakerBreakDuration > TimeSpan.Zero;
}
