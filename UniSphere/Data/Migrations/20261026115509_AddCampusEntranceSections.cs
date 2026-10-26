using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniSphere.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCampusEntranceSections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CampusEntranceSections",
                columns: table => new
                {
                    CampusEntranceId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampusEntranceSections", x => new { x.CampusEntranceId, x.Code });
                    table.ForeignKey(
                        name: "FK_CampusEntranceSections_CampusEntrances_CampusEntranceId",
                        column: x => x.CampusEntranceId,
                        principalTable: "CampusEntrances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CampusEntranceSections");
        }
    }
}
