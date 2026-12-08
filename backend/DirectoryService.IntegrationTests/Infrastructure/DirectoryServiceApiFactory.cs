using DirectoryService.Infrastructure.PostgreSQL;
using DirectoryService.Infrastructure.PostgreSQL.Database;
using FileService.Client;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shared.Framework.Data;

namespace DirectoryService.IntegrationTests.Infrastructure;

public sealed class DirectoryServiceApiFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;

    public DirectoryServiceApiFactory(string connectionString)
    {
        _connectionString = connectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<DirectoryServiceDbContext>>();
            services.RemoveAll<DirectoryServiceDbContext>();
            services.AddDbContext<DirectoryServiceDbContext>(options =>
                options.UseNpgsql(_connectionString));

            services.RemoveAll<IDbConnectionFactory>();
            services.AddSingleton<IDbConnectionFactory>(_ => new NpgsqlConnectionFactory(_connectionString));

            services.RemoveAll<IFileServiceClient>();
            services.AddSingleton<TestFileServiceClient>();
            services.AddSingleton<IFileServiceClient>(provider =>
                provider.GetRequiredService<TestFileServiceClient>());
        });
    }
}
