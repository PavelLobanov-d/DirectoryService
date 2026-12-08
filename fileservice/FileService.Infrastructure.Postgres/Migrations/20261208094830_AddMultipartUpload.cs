using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FileService.Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class AddMultipartUpload : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "upload_chunk_size",
                schema: "files",
                table: "media_assets",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "upload_id",
                schema: "files",
                table: "media_assets",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "upload_part_count",
                schema: "files",
                table: "media_assets",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "upload_chunk_size",
                schema: "files",
                table: "media_assets");

            migrationBuilder.DropColumn(
                name: "upload_id",
                schema: "files",
                table: "media_assets");

            migrationBuilder.DropColumn(
                name: "upload_part_count",
                schema: "files",
                table: "media_assets");
        }
    }
}
