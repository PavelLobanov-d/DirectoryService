using FileService.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DirectoryService.FileServiceAdapter;

public static class DependencyInjection
{
    public static IServiceCollection AddFileServiceAdapter(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddFileServiceClient(configuration);
        services.AddScoped<FileServiceConsumer>();

        return services;
    }
}
