using FileService.Core.MediaAssets;
using FileService.Infrastructure.Postgres.Database;
using FileService.Infrastructure.Postgres.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FileService.Infrastructure.Postgres;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        string? connectionString = configuration.GetConnectionString("FileService");

        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Строка подключения 'FileService' не настроена.");

        services.AddDbContext<FileServiceDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history")));

        services.AddScoped<IMediaAssetsRepository, MediaAssetsRepository>();

        return services;
    }
}
