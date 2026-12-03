using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FileService.Infrastructure.Postgres.Database;

public sealed class FileServiceDbContextFactory : IDesignTimeDbContextFactory<FileServiceDbContext>
{
#pragma warning disable S2068 // Design-time fallback for local migrations only.
    private const string DefaultConnectionString =
        "Host=localhost;Port=5432;Database=directory_service_db;Username=postgres;Password=postgres";
#pragma warning restore S2068

    public FileServiceDbContext CreateDbContext(string[] args)
    {
        string connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__FileService")
            ?? DefaultConnectionString;

        var options = new DbContextOptionsBuilder<FileServiceDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
            .Options;

        return new FileServiceDbContext(options);
    }
}
