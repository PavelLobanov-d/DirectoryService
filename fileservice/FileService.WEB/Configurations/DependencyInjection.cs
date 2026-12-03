using FileService.Core;
using FileService.Infrastructure.Postgres;
using Shared.Framework.Hosting;

namespace FileService.WEB.Configurations;

public static class DependencyInjection
{
    public static IServiceCollection AddProgramDependencies(this IServiceCollection services, IConfiguration configuration)
    {
        return services
            .AddSharedSerilog(configuration, "FileService")
            .AddSharedWebDefaults()
            .AddCore(configuration)
            .AddInfrastructure(configuration);
    }
}
