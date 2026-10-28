using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniSphere.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddImageCleanupClaims : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DeletionClaimed",
                table: "ImageCleanupJobs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "UploadCompleted",
                table: "ImageCleanupJobs",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeletionClaimed",
                table: "ImageCleanupJobs");

            migrationBuilder.DropColumn(
                name: "UploadCompleted",
                table: "ImageCleanupJobs");
        }
    }
}
