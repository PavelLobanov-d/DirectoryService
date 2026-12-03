using FileService.Domain.MediaAssets.Storage;
using FileService.Infrastructure.Postgres.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FileService.Infrastructure.Postgres.Configurations;

internal sealed class MediaStorageObjectConfiguration : IEntityTypeConfiguration<MediaStorageObject>
{
    public void Configure(EntityTypeBuilder<MediaStorageObject> builder)
    {
        builder.ToTable("media_storage_objects", "files");

        builder.HasKey(storage => storage.Id).HasName("pk_media_storage_objects");

        builder.Property(storage => storage.Id)
            .HasConversion<MediaConverters.MediaStorageObjectIdConverter>()
            .HasColumnName("id");

        builder.Property(storage => storage.MediaAssetId)
            .HasConversion<MediaConverters.MediaAssetIdConverter>()
            .HasColumnName("media_asset_id")
            .IsRequired();

        builder.Property(storage => storage.StorageKey)
            .HasConversion<MediaConverters.StorageKeyConverter>()
            .HasMaxLength(512)
            .HasColumnName("storage_key")
            .IsRequired();

        builder.Property(storage => storage.Checksum)
            .HasConversion<MediaConverters.ContentChecksumConverter>()
            .HasMaxLength(64)
            .HasColumnName("checksum")
            .IsRequired();

        builder.Property(storage => storage.ETag)
            .HasConversion<MediaConverters.StorageETagConverter>()
            .HasMaxLength(128)
            .HasColumnName("etag")
            .IsRequired();

        builder.Property(storage => storage.ContentType)
            .HasConversion<MediaConverters.MimeTypeConverter>()
            .HasMaxLength(127)
            .HasColumnName("content_type")
            .IsRequired();

        builder.Property(storage => storage.Size)
            .HasConversion<MediaConverters.MediaSizeConverter>()
            .HasColumnName("size_bytes")
            .IsRequired();

        builder.Property(storage => storage.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasIndex(storage => storage.MediaAssetId)
            .IsUnique()
            .HasDatabaseName("ux_media_storage_objects_media_asset_id");

        builder.HasIndex(storage => storage.StorageKey)
            .IsUnique()
            .HasDatabaseName("ux_media_storage_objects_storage_key");

        builder.HasIndex(storage => storage.Checksum)
            .HasDatabaseName("ix_media_storage_objects_checksum");
    }
}
