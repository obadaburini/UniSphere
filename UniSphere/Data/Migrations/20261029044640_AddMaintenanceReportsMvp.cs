using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniSphere.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMaintenanceReportsMvp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MaintenanceReports",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReporterUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    BuildingId = table.Column<int>(type: "int", nullable: false),
                    RoomNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Category = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResolvedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenanceReports", x => x.Id);
                    table.CheckConstraint("CK_MaintenanceReports_Category", "[Category] IN (1,2,3,4,5,6)");
                    table.CheckConstraint("CK_MaintenanceReports_Resolution", "([Status] = 2 AND [ResolvedAtUtc] IS NOT NULL) OR ([Status] <> 2 AND [ResolvedAtUtc] IS NULL)");
                    table.CheckConstraint("CK_MaintenanceReports_Status", "[Status] IN (0,1,2)");
                    table.ForeignKey(
                        name: "FK_MaintenanceReports_AspNetUsers_ReporterUserId",
                        column: x => x.ReporterUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaintenanceReports_Buildings_BuildingId",
                        column: x => x.BuildingId,
                        principalTable: "Buildings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceReports_BuildingId",
                table: "MaintenanceReports",
                column: "BuildingId");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceReports_Category_CreatedAtUtc_Id",
                table: "MaintenanceReports",
                columns: new[] { "Category", "CreatedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceReports_ReporterUserId_CreatedAtUtc_Id",
                table: "MaintenanceReports",
                columns: new[] { "ReporterUserId", "CreatedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceReports_Status_CreatedAtUtc_Id",
                table: "MaintenanceReports",
                columns: new[] { "Status", "CreatedAtUtc", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MaintenanceReports");
        }
    }
}
