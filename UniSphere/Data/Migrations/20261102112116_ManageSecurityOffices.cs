using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniSphere.Data.Migrations
{
    /// <inheritdoc />
    public partial class ManageSecurityOffices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Faculty",
                table: "SecurityOffices",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "SecurityOffices",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "SecurityOffices",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "SecurityOffices",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RoomCode",
                table: "SecurityOffices",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "SecurityOfficeId",
                table: "LostAndFoundItems",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SecurityOffices_Location",
                table: "SecurityOffices",
                sql: "([Latitude] IS NULL AND [Longitude] IS NULL AND [IsActive] = 0) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old required FK cannot represent new unassigned historical reports.
            // Refuse a lossy rollback rather than inventing an office ID or deleting reports.
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [LostAndFoundItems] WHERE [SecurityOfficeId] IS NULL) THROW 51004, 'Cannot revert while reports without a security office exist.', 1;");
            migrationBuilder.DropCheckConstraint(
                name: "CK_SecurityOffices_Location",
                table: "SecurityOffices");

            migrationBuilder.DropColumn(
                name: "Faculty",
                table: "SecurityOffices");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "SecurityOffices");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "SecurityOffices");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "SecurityOffices");

            migrationBuilder.DropColumn(
                name: "RoomCode",
                table: "SecurityOffices");

            migrationBuilder.AlterColumn<int>(
                name: "SecurityOfficeId",
                table: "LostAndFoundItems",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
