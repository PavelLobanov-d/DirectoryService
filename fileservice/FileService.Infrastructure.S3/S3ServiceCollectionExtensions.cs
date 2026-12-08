using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using FileService.Core.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FileService.Infrastructure.S3;

public static class S3ServiceCollectionExtensions
{
    public static IServiceCollection AddS3ObjectStorage(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<S3Options>()
            .Bind(configuration.GetSection(S3Options.SectionName))
            .Validate(
                options => options.HealthCheckTimeoutSeconds > 0,
                "HealthCheckTimeoutSeconds must be greater than zero.")
            .Validate(
                options => options.RequestTimeoutSeconds > 0,
                "RequestTimeoutSeconds must be greater than zero.")
            .Validate(
                options => string.IsNullOrWhiteSpace(options.Endpoint) ||
                           Uri.TryCreate(options.Endpoint, UriKind.Absolute, out _),
                "Endpoint must be an absolute URI.")
            .Validate(
                options => string.IsNullOrWhiteSpace(options.PublicEndpoint) ||
                           Uri.TryCreate(options.PublicEndpoint, UriKind.Absolute, out _),
                "PublicEndpoint must be an absolute URI.")
            .ValidateOnStart();

        services.AddSingleton(CreateS3ClientSet);
        services.AddSingleton<IObjectStorage, S3ObjectStorage>();
        services.AddHostedService<S3BucketInitializer>();

        return services;
    }

    internal static AmazonS3Config CreateS3Config(S3Options options) =>
        CreateS3Config(options, options.Endpoint);

    internal static AmazonS3Config CreateS3Config(S3Options options, string? endpoint)
    {
        ArgumentNullException.ThrowIfNull(options);

        string regionName = string.IsNullOrWhiteSpace(options.Region) ? "us-east-1" : options.Region;
        string actualEndpoint = endpoint ?? string.Empty;

        var config = new AmazonS3Config
        {
            ForcePathStyle = options.ForcePathStyle,
            UseHttp = !options.ShouldUseSslFor(actualEndpoint),
            Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds),
            MaxErrorRetry = 3,
        };

        if (string.IsNullOrWhiteSpace(actualEndpoint))
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(regionName);
        }
        else
        {
            // RegionEndpoint переопределяет ServiceURL. Для S3-совместимых сервисов
            // (MinIO, Yandex Object Storage) задаём адрес и регион подписи отдельно.
            config.ServiceURL = actualEndpoint;
            config.AuthenticationRegion = regionName;
        }

        return config;
    }

    private static S3ClientSet CreateS3ClientSet(IServiceProvider serviceProvider)
    {
        S3Options options = serviceProvider.GetRequiredService<IOptions<S3Options>>().Value;

        IAmazonS3 storageClient = CreateS3Client(options, options.Endpoint);
        string publicEndpoint = options.EffectivePublicEndpoint;

        IAmazonS3 presignClient =
            string.Equals(publicEndpoint, options.Endpoint, StringComparison.OrdinalIgnoreCase)
                ? storageClient
                : CreateS3Client(options, publicEndpoint);

        return new S3ClientSet(storageClient, presignClient);
    }

    private static IAmazonS3 CreateS3Client(S3Options options, string? endpoint)
    {
        AmazonS3Config config = CreateS3Config(options, endpoint);

        if (!string.IsNullOrWhiteSpace(options.AccessKey) &&
            !string.IsNullOrWhiteSpace(options.SecretKey))
        {
            return new AmazonS3Client(
                new BasicAWSCredentials(options.AccessKey, options.SecretKey),
                config);
        }

        return new AmazonS3Client(config);
    }
}
