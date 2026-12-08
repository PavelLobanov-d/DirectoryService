using FileService.Core;
using FileService.Infrastructure.Postgres;
using FileService.Infrastructure.S3;
using FileService.Infrastructure.S3.Health;
using Shared.Framework.Hosting;

namespace FileService.WEB.Configurations;

public static class DependencyInjection
{
    public static IServiceCollection AddProgramDependencies(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services
            .AddSharedSerilog(configuration, "FileService")
            .AddSharedWebDefaults()
            .AddCore(configuration)
            .AddInfrastructure(configuration)
            .AddS3ObjectStorage(configuration);

        services
            .AddHealthChecks()
            .AddCheck<S3HealthCheck>("object-storage", tags: ["ready"]);

        return services;
    }
}
