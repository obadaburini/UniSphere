using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace UniSphere.Data.Migrations
{
    /// <inheritdoc />
    public partial class BusRouteStops : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BusStops",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BusRouteId = table.Column<int>(type: "int", nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    Arabic = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    English = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Latitude = table.Column<double>(type: "float", nullable: false),
                    Longitude = table.Column<double>(type: "float", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusStops", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BusStops_BusRoutes_BusRouteId",
                        column: x => x.BusRouteId,
                        principalTable: "BusRoutes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Leave removed or relocated demo pickups alone during upgrades.
            migrationBuilder.Sql("""
                SET IDENTITY_INSERT [BusStops] ON;
                INSERT INTO [BusStops] ([Id], [BusRouteId], [Sequence], [Arabic], [English], [Latitude], [Longitude])
                SELECT r.Id, r.Id, 1, CONCAT(N'محطة تجريبية ', r.Id), CONCAT('Demo stop ', r.Id), s.Lat, s.Lng
                FROM [BusRoutes] r JOIN (VALUES
                    (1, 31.994, 35.934, 31.996337, 36.029449),
                    (2, 31.951, 35.946, 31.996515, 36.029995),
                    (3, 31.972, 35.905, 31.999513, 35.999929),
                    (4, 32.014, 35.873, 31.993747, 35.991222),
                    (5, 32.072, 36.087, 32.028677, 36.087218),
                    (6, 32.342, 36.204, 32.172109, 36.224778),
                    (7, 32.294, 36.323, 32.240668, 36.251561),
                    (8, 31.871, 36.005, 31.953023, 36.085449)
                ) s(Id, PickupLat, PickupLng, Lat, Lng)
                  ON r.Id = s.Id AND r.Latitude = s.PickupLat AND r.Longitude = s.PickupLng;
                SET IDENTITY_INSERT [BusStops] OFF;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_BusStops_BusRouteId_Sequence",
                table: "BusStops",
                columns: new[] { "BusRouteId", "Sequence" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BusStops");
        }
    }
}
