using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniSphere.Data.Migrations
{
    /// <inheritdoc />
    public partial class TransportationRedesign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Area",
                table: "BusRoutes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "BusRoutes",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<double>(
                name: "DemoLatitude",
                table: "Buses",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DemoLongitude",
                table: "Buses",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "Buses",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "FavoriteBusRoute",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    BusRouteId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FavoriteBusRoute", x => new { x.UserId, x.BusRouteId });
                    table.ForeignKey(
                        name: "FK_FavoriteBusRoute_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FavoriteBusRoute_BusRoutes_BusRouteId",
                        column: x => x.BusRouteId,
                        principalTable: "BusRoutes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "Area", "IsActive" },
                values: new object[] { 1, true });

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "Area", "IsActive" },
                values: new object[] { 1, true });

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "Area", "IsActive" },
                values: new object[] { 1, true });

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 4,
                columns: new[] { "Area", "IsActive" },
                values: new object[] { 1, true });

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 5,
                columns: new[] { "Area", "IsActive" },
                values: new object[] { 2, true });

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 6,
                columns: new[] { "Area", "IsActive" },
                values: new object[] { 3, true });

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 7,
                columns: new[] { "Area", "IsActive" },
                values: new object[] { 3, true });

            migrationBuilder.UpdateData(
                table: "BusRoutes",
                keyColumn: "Id",
                keyValue: 8,
                columns: new[] { "Area", "IsActive" },
                values: new object[] { 1, true });

            // Give the existing demo buses example locations in the newly added fields.
            // Match their original numbers so renamed fleet records keep their own location.
            migrationBuilder.Sql("""
                UPDATE bus
                SET DemoLatitude = point.Latitude, DemoLongitude = point.Longitude
                FROM Buses bus
                INNER JOIN (VALUES
                    (1, N'U-01', 31.9940000, 35.9340000),
                    (2, N'U-02', 31.9510000, 35.9460000),
                    (3, N'U-03', 31.9720000, 35.9050000),
                    (4, N'U-04', 32.0140000, 35.8730000),
                    (5, N'U-05', 32.0720000, 36.0870000),
                    (6, N'U-06', 32.3420000, 36.2040000),
                    (7, N'U-07', 32.2940000, 36.3230000),
                    (8, N'U-08', 31.8710000, 36.0050000)
                ) point(Id, Number, Latitude, Longitude) ON bus.Id = point.Id AND bus.Number = point.Number
                WHERE bus.DemoLatitude IS NULL AND bus.DemoLongitude IS NULL;

                INSERT INTO BusTrips (BusId, BusRouteId, Departure, Arrival, Status)
                SELECT bus.Id, route.Id, demo.Departure, demo.Arrival, demo.Status
                FROM (VALUES
                    (1, N'U-01', N'Tabarbour + Al-Istiqlal', CAST('09:00' AS time), CAST('09:45' AS time), 1),
                    (5, N'U-05', N'Zarqa', CAST('09:15' AS time), CAST('09:50' AS time), 2),
                    (8, N'U-08', N'Sahab', CAST('09:30' AS time), CAST('10:30' AS time), 4)
                ) demo(Id, Number, RouteName, Departure, Arrival, Status)
                INNER JOIN Buses bus ON bus.Id = demo.Id AND bus.Number = demo.Number
                INNER JOIN BusRoutes route ON route.Id = demo.Id AND route.English = demo.RouteName
                WHERE NOT EXISTS (
                    SELECT 1 FROM BusTrips trip
                    WHERE trip.BusId = bus.Id AND trip.BusRouteId = route.Id AND trip.Departure = demo.Departure
                );
                """);

            migrationBuilder.CreateIndex(
                name: "IX_FavoriteBusRoute_BusRouteId",
                table: "FavoriteBusRoute",
                column: "BusRouteId");
        }

        /// <inheritdoc />
        // Retain trip rows; these may have been edited after the upgrade.
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FavoriteBusRoute");

            migrationBuilder.DropColumn(
                name: "Area",
                table: "BusRoutes");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "BusRoutes");

            migrationBuilder.DropColumn(
                name: "DemoLatitude",
                table: "Buses");

            migrationBuilder.DropColumn(
                name: "DemoLongitude",
                table: "Buses");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Buses");
        }
    }
}
