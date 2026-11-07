using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniSphere.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261107193000_RemoveMaintenanceSection")]
public partial class RemoveMaintenanceSection : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Section",
            table: "MaintenanceReports");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Section",
            table: "MaintenanceReports",
            type: "nvarchar(30)",
            maxLength: 30,
            nullable: true);
    }
}
