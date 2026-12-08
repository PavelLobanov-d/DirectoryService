using FluentValidation;
using FileService.Core.MediaAssets;
using FileService.Core.MediaAssets.Register;
using FileService.Core.Options;
using FileService.Core.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shared.Core.Abstractions;

namespace FileService.Core;

public static class DependencyInjection
{
    public static IServiceCollection AddCore(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MediaOptions>(configuration.GetSection(MediaOptions.SectionName));
        services.Configure<ObjectStorageOptions>(configuration.GetSection(ObjectStorageOptions.SectionName));

        services.AddSingleton<IStorageBucketResolver, StorageBucketResolver>();
        services.AddSingleton<IMediaStorageLocationFactory, MediaStorageLocationFactory>();
        services.AddScoped<MediaStorageCleanupService>();
        services.AddScoped<MediaStorageObjectFactory>();
        services.AddScoped<MediaCompletionService>();

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.Scan(scan => scan
            .FromAssemblyOf<RegisterMediaAssetHandler>()
            .AddClasses(classes => classes.AssignableTo(typeof(ICommandHandler<,>)))
            .AsSelfWithInterfaces()
            .WithScopedLifetime());

        return services;
    }
}
