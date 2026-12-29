using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace UniSphere.Data.Migrations
{
    /// <inheritdoc />
    public partial class CampusTransportation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Buses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Number = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Capacity = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Buses", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BusRoutes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Arabic = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    English = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PickupAr = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    PickupEn = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Latitude = table.Column<double>(type: "float", nullable: false),
                    Longitude = table.Column<double>(type: "float", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusRoutes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BusTrips",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BusId = table.Column<int>(type: "int", nullable: false),
                    BusRouteId = table.Column<int>(type: "int", nullable: false),
                    Departure = table.Column<TimeOnly>(type: "time", nullable: false),
                    Arrival = table.Column<TimeOnly>(type: "time", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusTrips", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BusTrips_BusRoutes_BusRouteId",
                        column: x => x.BusRouteId,
                        principalTable: "BusRoutes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BusTrips_Buses_BusId",
                        column: x => x.BusId,
                        principalTable: "Buses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "BusRoutes",
                columns: new[] { "Id", "Arabic", "English", "Latitude", "Longitude", "PickupAr", "PickupEn" },
                values: new object[,]
                {
                    { 1, "طبربور + الاستقلال", "Tabarbour + Al-Istiqlal", 31.994, 35.933999999999997, "موقف طبربور + الاستقلال", "Tabarbour + Al-Istiqlal stop" },
                    { 2, "رغدان", "Raghadan", 31.951000000000001, 35.945999999999998, "موقف رغدان", "Raghadan stop" },
                    { 3, "وزارة الداخلية", "Ministry of Interior", 31.972000000000001, 35.905000000000001, "موقف وزارة الداخلية", "Ministry of Interior stop" },
                    { 4, "الجامعة الأردنية", "University of Jordan", 32.014000000000003, 35.872999999999998, "موقف الجامعة الأردنية", "University of Jordan stop" },
                    { 5, "الزرقاء", "Zarqa", 32.072000000000003, 36.087000000000003, "موقف الزرقاء", "Zarqa stop" },
                    { 6, "المفرق", "Mafraq", 32.341999999999999, 36.204000000000001, "موقف المفرق", "Mafraq stop" },
                    { 7, "مخيم الزعتري", "Zaatari Camp", 32.293999999999997, 36.323, "موقف مخيم الزعتري", "Zaatari Camp stop" },
                    { 8, "سحاب", "Sahab", 31.870999999999999, 36.005000000000003, "موقف سحاب", "Sahab stop" }
                });

            migrationBuilder.InsertData(
                table: "Buses",
                columns: new[] { "Id", "Capacity", "Number" },
                values: new object[,]
                {
                    { 1, 45, "U-01" },
                    { 2, 45, "U-02" },
                    { 3, 45, "U-03" },
                    { 4, 45, "U-04" },
                    { 5, 45, "U-05" },
                    { 6, 45, "U-06" },
                    { 7, 45, "U-07" },
                    { 8, 45, "U-08" }
                });

            migrationBuilder.InsertData(
                table: "BusTrips",
                columns: new[] { "Id", "Arrival", "BusId", "BusRouteId", "Departure", "Status" },
                values: new object[,]
                {
                    { 1, new TimeOnly(7, 45, 0), 1, 1, new TimeOnly(7, 0, 0), 0 },
                    { 2, new TimeOnly(8, 0, 0), 2, 2, new TimeOnly(7, 15, 0), 0 },
                    { 3, new TimeOnly(8, 20, 0), 3, 3, new TimeOnly(7, 30, 0), 0 },
                    { 4, new TimeOnly(8, 40, 0), 4, 4, new TimeOnly(8, 0, 0), 0 },
                    { 5, new TimeOnly(7, 35, 0), 5, 5, new TimeOnly(7, 0, 0), 0 },
                    { 6, new TimeOnly(7, 30, 0), 6, 6, new TimeOnly(6, 45, 0), 0 },
                    { 7, new TimeOnly(7, 40, 0), 7, 7, new TimeOnly(6, 30, 0), 0 },
                    { 8, new TimeOnly(8, 10, 0), 8, 8, new TimeOnly(7, 10, 0), 0 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Buses_Number",
                table: "Buses",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BusTrips_BusId",
                table: "BusTrips",
                column: "BusId");

            migrationBuilder.CreateIndex(
                name: "IX_BusTrips_BusRouteId",
                table: "BusTrips",
                column: "BusRouteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BusTrips");

            migrationBuilder.DropTable(
                name: "BusRoutes");

            migrationBuilder.DropTable(
                name: "Buses");
        }
    }
}
