using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FileService.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class InitialMediaAssets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "files");

            migrationBuilder.CreateTable(
                name: "media_assets",
                schema: "files",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    purpose = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    original_file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    content_type = table.Column<string>(type: "character varying(127)", maxLength: 127, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    uploaded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    is_temporary = table.Column<bool>(type: "boolean", nullable: false),
                    target_entity_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    target_entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    failure_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    asset_kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_media_assets", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "media_storage_objects",
                schema: "files",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    media_asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                    storage_key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    checksum = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    etag = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    content_type = table.Column<string>(type: "character varying(127)", maxLength: 127, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_media_storage_objects", x => x.id);
                    table.ForeignKey(
                        name: "fk_media_storage_objects_media_assets_media_asset_id",
                        column: x => x.media_asset_id,
                        principalSchema: "files",
                        principalTable: "media_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_media_assets_created_at",
                schema: "files",
                table: "media_assets",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_media_assets_purpose",
                schema: "files",
                table: "media_assets",
                column: "purpose");

            migrationBuilder.CreateIndex(
                name: "ix_media_assets_status",
                schema: "files",
                table: "media_assets",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_media_assets_target",
                schema: "files",
                table: "media_assets",
                columns: new[] { "target_entity_type", "target_entity_id" });

            migrationBuilder.CreateIndex(
                name: "ix_media_assets_temporary_target",
                schema: "files",
                table: "media_assets",
                columns: new[] { "is_temporary", "target_entity_type", "target_entity_id" });

            migrationBuilder.CreateIndex(
                name: "ix_media_assets_uploaded_by",
                schema: "files",
                table: "media_assets",
                column: "uploaded_by");

            migrationBuilder.CreateIndex(
                name: "ix_media_storage_objects_checksum",
                schema: "files",
                table: "media_storage_objects",
                column: "checksum");

            migrationBuilder.CreateIndex(
                name: "ux_media_storage_objects_media_asset_id",
                schema: "files",
                table: "media_storage_objects",
                column: "media_asset_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_media_storage_objects_storage_key",
                schema: "files",
                table: "media_storage_objects",
                column: "storage_key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "media_storage_objects",
                schema: "files");

            migrationBuilder.DropTable(
                name: "media_assets",
                schema: "files");
        }
    }
}
