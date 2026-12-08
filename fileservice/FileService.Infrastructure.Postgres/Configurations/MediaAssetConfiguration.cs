using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using FileService.Infrastructure.Postgres.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FileService.Infrastructure.Postgres.Configurations;

internal sealed class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.ToTable("media_assets", "files");
        builder.HasKey(asset => asset.Id).HasName("pk_media_assets");

        ConfigureDiscriminator(builder);
        ConfigureIdentity(builder);
        ConfigureContent(builder);
        ConfigureLifecycle(builder);
        ConfigureIndexes(builder);
        ConfigureRelationships(builder);

        builder.Ignore(asset => asset.Kind);
        builder.Ignore(asset => asset.Target);
        builder.Ignore(asset => asset.IsMultipartUpload);
    }

    private static void ConfigureDiscriminator(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.HasDiscriminator<string>("asset_kind")
            .HasValue<ImageMediaAsset>("image")
            .HasValue<VideoMediaAsset>("video")
            .HasValue<DocumentMediaAsset>("document");

        builder.Property<string>("asset_kind")
            .HasColumnName("asset_kind")
            .HasMaxLength(32)
            .IsRequired();
    }

    private static void ConfigureIdentity(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.Property(asset => asset.Id)
            .HasConversion<MediaConverters.MediaAssetIdConverter>()
            .HasColumnName("id");

        builder.Property(asset => asset.UploadedBy)
            .HasConversion<MediaConverters.UploaderIdConverter>()
            .HasColumnName("uploaded_by")
            .IsRequired();
    }

    private static void ConfigureContent(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.Property(asset => asset.Purpose)
            .HasConversion<string>()
            .HasMaxLength(32)
            .HasColumnName("purpose")
            .IsRequired();

        builder.Property(asset => asset.OriginalFileName)
            .HasConversion<MediaConverters.FileNameConverter>()
            .HasMaxLength(255)
            .HasColumnName("original_file_name")
            .IsRequired();

        builder.Property(asset => asset.ContentType)
            .HasConversion<MediaConverters.MimeTypeConverter>()
            .HasMaxLength(127)
            .HasColumnName("content_type")
            .IsRequired();

        builder.Property(asset => asset.Size)
            .HasConversion<MediaConverters.MediaSizeConverter>()
            .HasColumnName("size_bytes")
            .IsRequired();
    }

    private static void ConfigureLifecycle(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.Property(asset => asset.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .HasColumnName("status")
            .IsRequired();

        builder.Property(asset => asset.IsTemporary)
            .HasColumnName("is_temporary")
            .IsRequired();

        builder.Property(asset => asset.TargetEntityType)
            .HasColumnName("target_entity_type")
            .HasMaxLength(100);

        builder.Property(asset => asset.TargetEntityId)
            .HasColumnName("target_entity_id");

        builder.Property(asset => asset.FailureReason)
            .HasConversion<MediaConverters.MediaFailureReasonConverter>()
            .HasMaxLength(500)
            .HasColumnName("failure_reason");

        builder.Property(asset => asset.UploadId)
            .HasColumnName("upload_id")
            .HasMaxLength(1024);

        builder.Property(asset => asset.UploadChunkSize)
            .HasColumnName("upload_chunk_size");

        builder.Property(asset => asset.UploadPartCount)
            .HasColumnName("upload_part_count");

        builder.Property(asset => asset.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(asset => asset.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(asset => asset.ExpiresAt)
            .HasColumnName("expires_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(asset => asset.DeletedAt)
            .HasColumnName("deleted_at")
            .HasColumnType("timestamp with time zone");
    }

    private static void ConfigureIndexes(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.HasIndex(asset => asset.Status)
            .HasDatabaseName("ix_media_assets_status");

        builder.HasIndex(asset => asset.Purpose)
            .HasDatabaseName("ix_media_assets_purpose");

        builder.HasIndex(asset => new { asset.IsTemporary, asset.TargetEntityType, asset.TargetEntityId })
            .HasDatabaseName("ix_media_assets_temporary_target");

        builder.HasIndex(asset => new { asset.TargetEntityType, asset.TargetEntityId })
            .HasDatabaseName("ix_media_assets_target");

        builder.HasIndex(asset => asset.UploadedBy)
            .HasDatabaseName("ix_media_assets_uploaded_by");

        builder.HasIndex(asset => asset.CreatedAt)
            .HasDatabaseName("ix_media_assets_created_at");
    }

    private static void ConfigureRelationships(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.HasOne(asset => asset.Storage)
            .WithOne()
            .HasForeignKey<MediaStorageObject>(storage => storage.MediaAssetId)
            .HasConstraintName("fk_media_storage_objects_media_assets_media_asset_id")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
