using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using Microsoft.EntityFrameworkCore;

namespace FileService.Infrastructure.Postgres.Database;

public sealed class FileServiceDbContext : DbContext
{
    public FileServiceDbContext(DbContextOptions<FileServiceDbContext> options)
        : base(options)
    {
    }

    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();

    public DbSet<MediaStorageObject> MediaStorageObjects => Set<MediaStorageObject>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("files");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FileServiceDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
