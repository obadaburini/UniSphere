using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniSphere.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCampusWalkingPaths : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CampusNodes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Latitude = table.Column<double>(type: "float", nullable: false),
                    Longitude = table.Column<double>(type: "float", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampusNodes", x => x.Id);
                    table.CheckConstraint("CK_CampusNodes_Coordinates", "[Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180");
                });

            migrationBuilder.CreateTable(
                name: "CampusEdges",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StartNodeId = table.Column<int>(type: "int", nullable: false),
                    EndNodeId = table.Column<int>(type: "int", nullable: false),
                    DistanceMeters = table.Column<double>(type: "float", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampusEdges", x => x.Id);
                    table.CheckConstraint("CK_CampusEdges_Distance", "[DistanceMeters] > 0");
                    table.CheckConstraint("CK_CampusEdges_NodeOrder", "[StartNodeId] < [EndNodeId]");
                    table.ForeignKey(
                        name: "FK_CampusEdges_CampusNodes_EndNodeId",
                        column: x => x.EndNodeId,
                        principalTable: "CampusNodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampusEdges_CampusNodes_StartNodeId",
                        column: x => x.StartNodeId,
                        principalTable: "CampusNodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampusEdges_EndNodeId",
                table: "CampusEdges",
                column: "EndNodeId");

            migrationBuilder.CreateIndex(
                name: "IX_CampusEdges_StartNodeId_EndNodeId",
                table: "CampusEdges",
                columns: new[] { "StartNodeId", "EndNodeId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CampusEdges");

            migrationBuilder.DropTable(
                name: "CampusNodes");
        }
    }
}
