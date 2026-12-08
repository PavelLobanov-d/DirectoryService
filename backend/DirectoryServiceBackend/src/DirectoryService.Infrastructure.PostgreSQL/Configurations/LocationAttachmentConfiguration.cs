using DirectoryService.Domain.Locations;
using DirectoryService.Infrastructure.PostgreSQL.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DirectoryService.Infrastructure.PostgreSQL.Configurations;

internal sealed class LocationAttachmentConfiguration : IEntityTypeConfiguration<LocationAttachment>
{
    public void Configure(EntityTypeBuilder<LocationAttachment> builder)
    {
        builder.ToTable("location_attachments");

        builder.HasKey(attachment => attachment.Id).HasName("PK_location_attachments");

        builder.Property(attachment => attachment.Id)
            .HasConversion<LocationAttachmentIdConverter>()
            .HasColumnName("id")
            .IsRequired();

        builder.Property(attachment => attachment.LocationId)
            .HasConversion<LocationIdConverter>()
            .HasColumnName("location_id")
            .IsRequired();

        builder.Property(attachment => attachment.MediaAssetId)
            .HasColumnName("media_asset_id")
            .IsRequired();

        builder.Property(attachment => attachment.Kind)
            .HasConversion<string>()
            .HasMaxLength(32)
            .HasColumnName("kind")
            .IsRequired();

        builder.Property(attachment => attachment.FileName)
            .HasMaxLength(255)
            .HasColumnName("file_name")
            .IsRequired();

        builder.Property(attachment => attachment.ContentType)
            .HasMaxLength(127)
            .HasColumnName("content_type")
            .IsRequired();

        builder.Property(attachment => attachment.SizeBytes)
            .HasColumnName("size_bytes")
            .IsRequired();

        builder.Property(attachment => attachment.Purpose)
            .HasMaxLength(32)
            .HasColumnName("purpose")
            .IsRequired();

        builder.Property(attachment => attachment.AttachedAt)
            .HasColumnType("timestamp with time zone")
            .HasColumnName("attached_at")
            .IsRequired();

        builder.Property(attachment => attachment.UpdatedAt)
            .HasColumnType("timestamp with time zone")
            .HasColumnName("updated_at")
            .IsRequired();

        builder.HasOne<Location>()
            .WithMany()
            .HasForeignKey(attachment => attachment.LocationId)
            .HasConstraintName("FK_location_attachments_locations_location_id")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(attachment => attachment.LocationId)
            .HasDatabaseName("IX_location_attachments_location_id");

        builder.HasIndex(attachment => new { attachment.LocationId, attachment.MediaAssetId })
            .IsUnique()
            .HasDatabaseName("UX_location_attachments_location_media_asset");
    }
}
