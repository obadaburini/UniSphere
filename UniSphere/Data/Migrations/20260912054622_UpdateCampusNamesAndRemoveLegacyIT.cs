using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniSphere.Data.Migrations
{
    /// <inheritdoc />
    public partial class UpdateCampusNamesAndRemoveLegacyIT : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Exact code AND name: never remove the real IT faculty in Al-Farouq.
            // EF applies the ordered deletes and renames in one migration transaction.
            migrationBuilder.Sql("""
                DECLARE @LegacyBuildings TABLE (Id int PRIMARY KEY);
                INSERT INTO @LegacyBuildings SELECT Id FROM Buildings WITH (UPDLOCK, HOLDLOCK)
                    WHERE Code = N'IT' AND Name = N'Faculty of Information Technology';
                DECLARE @LegacyFloors TABLE (Id int PRIMARY KEY);
                INSERT INTO @LegacyFloors SELECT Id FROM Floors WHERE BuildingId IN (SELECT Id FROM @LegacyBuildings);
                DECLARE @LegacyNodes TABLE (Id int PRIMARY KEY);
                INSERT INTO @LegacyNodes SELECT Id FROM NavigationNodes WHERE FloorId IN (SELECT Id FROM @LegacyFloors);
                DELETE FROM NavigationEdges WHERE FromNodeId IN (SELECT Id FROM @LegacyNodes) OR ToNodeId IN (SELECT Id FROM @LegacyNodes);
                DELETE FROM NavigationNodes WHERE Id IN (SELECT Id FROM @LegacyNodes);
                DELETE FROM Rooms WHERE FloorId IN (SELECT Id FROM @LegacyFloors);
                DELETE FROM Floors WHERE Id IN (SELECT Id FROM @LegacyFloors);
                DELETE FROM BuildingCodes WHERE BuildingId IN (SELECT Id FROM @LegacyBuildings);
                DELETE FROM BuildingContents WHERE BuildingId IN (SELECT Id FROM @LegacyBuildings);
                DELETE FROM BuildingAliases WHERE BuildingId IN (SELECT Id FROM @LegacyBuildings);
                DELETE FROM Buildings WHERE Id IN (SELECT Id FROM @LegacyBuildings);

                UPDATE Buildings SET Name = CASE Code
                    WHEN N'ت' THEN N'كلية العلوم المساندة'
                    WHEN N'ص' THEN N'كلية الصحافة والإعلام'
                    WHEN N'ط' THEN N'كلية طب الاسنان'
                    WHEN N'ل' THEN N'مبنى كلية الهندسة' END,
                    OfficialNameConfirmed = 1
                WHERE Code IN (N'ت', N'ص', N'ط', N'ل');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("This data cleanup cannot reconstruct deleted Campus records. Restore the pre-migration backup if reversal is required.");
        }
    }
}
