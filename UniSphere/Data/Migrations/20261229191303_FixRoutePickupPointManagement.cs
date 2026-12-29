using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniSphere.Data.Migrations
{
    /// <inheritdoc />
    public partial class FixRoutePickupPointManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BusTrips_BusRoutes_BusRouteId",
                table: "BusTrips");

            migrationBuilder.DropForeignKey(
                name: "FK_BusTrips_Buses_BusId",
                table: "BusTrips");

            migrationBuilder.AddColumn<bool>(
                name: "IsManual",
                table: "BusRouteAssignments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddForeignKey(
                name: "FK_BusTrips_BusRoutes_BusRouteId",
                table: "BusTrips",
                column: "BusRouteId",
                principalTable: "BusRoutes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BusTrips_Buses_BusId",
                table: "BusTrips",
                column: "BusId",
                principalTable: "Buses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BusTrips_BusRoutes_BusRouteId",
                table: "BusTrips");

            migrationBuilder.DropForeignKey(
                name: "FK_BusTrips_Buses_BusId",
                table: "BusTrips");

            migrationBuilder.DropColumn(
                name: "IsManual",
                table: "BusRouteAssignments");

            migrationBuilder.AddForeignKey(
                name: "FK_BusTrips_BusRoutes_BusRouteId",
                table: "BusTrips",
                column: "BusRouteId",
                principalTable: "BusRoutes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_BusTrips_Buses_BusId",
                table: "BusTrips",
                column: "BusId",
                principalTable: "Buses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
