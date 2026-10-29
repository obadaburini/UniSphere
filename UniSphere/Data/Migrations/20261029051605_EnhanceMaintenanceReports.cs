using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniSphere.Data.Migrations
{
    /// <inheritdoc />
    public partial class EnhanceMaintenanceReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Floor",
                table: "MaintenanceReports",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LocationKey",
                table: "MaintenanceReports",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LocationType",
                table: "MaintenanceReports",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Section",
                table: "MaintenanceReports",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubmissionId",
                table: "MaintenanceReports",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MaintenanceNotifications",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RecipientUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ReportId = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: true),
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReadAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenanceNotifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MaintenanceNotifications_AspNetUsers_RecipientUserId",
                        column: x => x.RecipientUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaintenanceNotifications_MaintenanceReports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "MaintenanceReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MaintenanceReportNotes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReportId = table.Column<int>(type: "int", nullable: false),
                    AuthorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Content = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IsPublic = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenanceReportNotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MaintenanceReportNotes_AspNetUsers_AuthorUserId",
                        column: x => x.AuthorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaintenanceReportNotes_MaintenanceReports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "MaintenanceReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MaintenanceReportPhotos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReportId = table.Column<int>(type: "int", nullable: true),
                    StorageKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UploadCompleted = table.Column<bool>(type: "bit", nullable: false),
                    CleanupClaimed = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenanceReportPhotos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MaintenanceReportPhotos_MaintenanceReports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "MaintenanceReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MaintenanceStatusHistory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReportId = table.Column<int>(type: "int", nullable: false),
                    PreviousStatus = table.Column<int>(type: "int", nullable: false),
                    NewStatus = table.Column<int>(type: "int", nullable: false),
                    ChangedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ChangedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenanceStatusHistory", x => x.Id);
                    table.CheckConstraint("CK_MaintenanceHistory_Status", "[PreviousStatus] IN (0,1,2) AND [NewStatus] IN (0,1,2) AND [PreviousStatus] <> [NewStatus]");
                    table.ForeignKey(
                        name: "FK_MaintenanceStatusHistory_AspNetUsers_ChangedByUserId",
                        column: x => x.ChangedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaintenanceStatusHistory_MaintenanceReports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "MaintenanceReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceReports_BuildingId_Category_LocationKey_Status",
                table: "MaintenanceReports",
                columns: new[] { "BuildingId", "Category", "LocationKey", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceReports_ReporterUserId_SubmissionId",
                table: "MaintenanceReports",
                columns: new[] { "ReporterUserId", "SubmissionId" },
                unique: true,
                filter: "[SubmissionId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MaintenanceReports_LocationType",
                table: "MaintenanceReports",
                sql: "[LocationType] IS NULL OR [LocationType] IN (1,2,3,4,5,6)");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceNotifications_RecipientUserId_EventId",
                table: "MaintenanceNotifications",
                columns: new[] { "RecipientUserId", "EventId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceNotifications_RecipientUserId_ReadAtUtc_CreatedAtUtc",
                table: "MaintenanceNotifications",
                columns: new[] { "RecipientUserId", "ReadAtUtc", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceNotifications_ReportId",
                table: "MaintenanceNotifications",
                column: "ReportId");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceReportNotes_AuthorUserId",
                table: "MaintenanceReportNotes",
                column: "AuthorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceReportNotes_ReportId_AuthorUserId_RequestId",
                table: "MaintenanceReportNotes",
                columns: new[] { "ReportId", "AuthorUserId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceReportPhotos_ReportId_CreatedAtUtc",
                table: "MaintenanceReportPhotos",
                columns: new[] { "ReportId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceReportPhotos_StorageKey",
                table: "MaintenanceReportPhotos",
                column: "StorageKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceStatusHistory_ChangedByUserId",
                table: "MaintenanceStatusHistory",
                column: "ChangedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceStatusHistory_ReportId_ChangedAtUtc",
                table: "MaintenanceStatusHistory",
                columns: new[] { "ReportId", "ChangedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MaintenanceNotifications");

            migrationBuilder.DropTable(
                name: "MaintenanceReportNotes");

            migrationBuilder.DropTable(
                name: "MaintenanceReportPhotos");

            migrationBuilder.DropTable(
                name: "MaintenanceStatusHistory");

            migrationBuilder.DropIndex(
                name: "IX_MaintenanceReports_BuildingId_Category_LocationKey_Status",
                table: "MaintenanceReports");

            migrationBuilder.DropIndex(
                name: "IX_MaintenanceReports_ReporterUserId_SubmissionId",
                table: "MaintenanceReports");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MaintenanceReports_LocationType",
                table: "MaintenanceReports");

            migrationBuilder.DropColumn(
                name: "Floor",
                table: "MaintenanceReports");

            migrationBuilder.DropColumn(
                name: "LocationKey",
                table: "MaintenanceReports");

            migrationBuilder.DropColumn(
                name: "LocationType",
                table: "MaintenanceReports");

            migrationBuilder.DropColumn(
                name: "Section",
                table: "MaintenanceReports");

            migrationBuilder.DropColumn(
                name: "SubmissionId",
                table: "MaintenanceReports");

        }
    }
}
