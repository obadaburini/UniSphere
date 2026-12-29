using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniSphere.Data.Migrations
{
    /// <inheritdoc />
    public partial class RouteManagementEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "OperatingDays",
                table: "BusRoutes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "BusRouteAssignments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BusRouteId = table.Column<int>(type: "int", nullable: false),
                    BusId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusRouteAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BusRouteAssignments_BusRoutes_BusRouteId",
                        column: x => x.BusRouteId,
                        principalTable: "BusRoutes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BusRouteAssignments_Buses_BusId",
                        column: x => x.BusId,
                        principalTable: "Buses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Preserve the route/bus associations already represented by historical trips.
            migrationBuilder.Sql("""
                INSERT INTO [BusRouteAssignments] ([BusRouteId], [BusId])
                SELECT DISTINCT t.[BusRouteId], t.[BusId]
                FROM [BusTrips] AS t
                WHERE NOT EXISTS (
                    SELECT 1 FROM [BusRouteAssignments] AS a
                    WHERE a.[BusRouteId] = t.[BusRouteId] AND a.[BusId] = t.[BusId]);
                """);

            migrationBuilder.CreateTable(
                name: "RouteDepartures",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BusRouteId = table.Column<int>(type: "int", nullable: false),
                    DepartureTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    TargetLectureTime = table.Column<TimeOnly>(type: "time", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RouteDepartures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RouteDepartures_BusRoutes_BusRouteId",
                        column: x => x.BusRouteId,
                        principalTable: "BusRoutes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 1,
                column: "OperatingDays",
                value: 0);

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 2,
                column: "OperatingDays",
                value: 0);

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 3,
                column: "OperatingDays",
                value: 0);

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 4,
                column: "OperatingDays",
                value: 0);

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 5,
                column: "OperatingDays",
                value: 0);

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 6,
                column: "OperatingDays",
                value: 0);

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 7,
                column: "OperatingDays",
                value: 0);

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 8,
                column: "OperatingDays",
                value: 0);

            migrationBuilder.CreateIndex(
                name: "IX_BusRouteAssignments_BusId",
                table: "BusRouteAssignments",
                column: "BusId");

            migrationBuilder.CreateIndex(
                name: "IX_BusRouteAssignments_BusRouteId_BusId",
                table: "BusRouteAssignments",
                columns: new[] { "BusRouteId", "BusId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RouteDepartures_BusRouteId_DepartureTime",
                table: "RouteDepartures",
                columns: new[] { "BusRouteId", "DepartureTime" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BusRouteAssignments");

            migrationBuilder.DropTable(
                name: "RouteDepartures");

            migrationBuilder.DropColumn(
                name: "OperatingDays",
                table: "BusRoutes");
        }
    }
}
