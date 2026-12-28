using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniSphere.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCampusDirectoryStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Earlier local work applied this schema under a migration absent from the source tree.
            // Guard each object so both that database and a fresh installation can upgrade safely.
            migrationBuilder.Sql("""
                IF COL_LENGTH('Buildings','ReferenceKey') IS NULL ALTER TABLE Buildings ADD ReferenceKey nvarchar(60) NULL;
                IF COL_LENGTH('Buildings','Category') IS NULL ALTER TABLE Buildings ADD Category nvarchar(40) NOT NULL DEFAULT N'Other';
                IF COL_LENGTH('Buildings','OfficialNameConfirmed') IS NULL ALTER TABLE Buildings ADD OfficialNameConfirmed bit NOT NULL DEFAULT 1;
                IF OBJECT_ID('CampusSeedExclusions') IS NULL CREATE TABLE CampusSeedExclusions ([Key] nvarchar(160) NOT NULL CONSTRAINT PK_CampusSeedExclusions PRIMARY KEY);
                IF OBJECT_ID('BuildingCodes') IS NULL CREATE TABLE BuildingCodes (
                    Id int IDENTITY NOT NULL CONSTRAINT PK_BuildingCodes PRIMARY KEY,
                    BuildingId int NOT NULL CONSTRAINT FK_BuildingCodes_Buildings_BuildingId REFERENCES Buildings(Id),
                    Value nvarchar(30) COLLATE Latin1_General_100_CI_AS NOT NULL, IsActive bit NOT NULL, SeedKey nvarchar(80) NULL);
                IF OBJECT_ID('BuildingContents') IS NULL CREATE TABLE BuildingContents (
                    Id int IDENTITY NOT NULL CONSTRAINT PK_BuildingContents PRIMARY KEY,
                    BuildingId int NOT NULL CONSTRAINT FK_BuildingContents_Buildings_BuildingId REFERENCES Buildings(Id),
                    Name nvarchar(150) NOT NULL, Type int NOT NULL, IsActive bit NOT NULL, SeedKey nvarchar(80) NULL);
                IF OBJECT_ID('BuildingAliases') IS NULL CREATE TABLE BuildingAliases (
                    Id int IDENTITY NOT NULL CONSTRAINT PK_BuildingAliases PRIMARY KEY,
                    BuildingId int NOT NULL CONSTRAINT FK_BuildingAliases_Buildings_BuildingId REFERENCES Buildings(Id),
                    Name nvarchar(150) COLLATE Latin1_General_100_CI_AS NOT NULL, IsActive bit NOT NULL, SeedKey nvarchar(80) NULL);
                """);
            migrationBuilder.Sql("""
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('Buildings') AND name='IX_Buildings_ReferenceKey')
                    CREATE UNIQUE INDEX IX_Buildings_ReferenceKey ON Buildings(ReferenceKey) WHERE ReferenceKey IS NOT NULL;
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('BuildingCodes') AND name='IX_BuildingCodes_Value')
                    CREATE UNIQUE INDEX IX_BuildingCodes_Value ON BuildingCodes(Value);
                """);
            foreach (var table in new[] { "BuildingCodes", "BuildingContents", "BuildingAliases" })
            {
                migrationBuilder.Sql($"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('{table}') AND name='IX_{table}_BuildingId_SeedKey') CREATE UNIQUE INDEX IX_{table}_BuildingId_SeedKey ON {table}(BuildingId,SeedKey) WHERE SeedKey IS NOT NULL;");
                if (table != "BuildingCodes") migrationBuilder.Sql($"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('{table}') AND name='IX_{table}_BuildingId_Name') CREATE UNIQUE INDEX IX_{table}_BuildingId_Name ON {table}(BuildingId,Name);");
            }
            // Protect primary/additional code ownership even for concurrent requests and direct SQL writes.
            migrationBuilder.Sql("""
                CREATE OR ALTER TRIGGER TR_Buildings_CodeOwnership ON Buildings AFTER INSERT, UPDATE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM inserted i JOIN BuildingCodes c WITH (UPDLOCK, HOLDLOCK) ON REPLACE(c.Value,N'ـ',N'') = REPLACE(i.Code,N'ـ',N''))
                        THROW 51001, 'Building code already assigned.', 1;
                END
                """);
            migrationBuilder.Sql("""
                CREATE OR ALTER TRIGGER TR_BuildingCodes_CodeOwnership ON BuildingCodes AFTER INSERT, UPDATE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM inserted i JOIN Buildings b WITH (UPDLOCK, HOLDLOCK) ON REPLACE(b.Code,N'ـ',N'') = REPLACE(i.Value,N'ـ',N''))
                        THROW 51001, 'Building code already assigned.', 1;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER TR_Buildings_CodeOwnership; DROP TRIGGER TR_BuildingCodes_CodeOwnership;");
            migrationBuilder.DropTable("BuildingAliases"); migrationBuilder.DropTable("BuildingContents"); migrationBuilder.DropTable("BuildingCodes"); migrationBuilder.DropTable("CampusSeedExclusions");
            migrationBuilder.DropIndex("IX_Buildings_ReferenceKey", "Buildings");
            migrationBuilder.DropColumn("ReferenceKey", "Buildings"); migrationBuilder.DropColumn("Category", "Buildings"); migrationBuilder.DropColumn("OfficialNameConfirmed", "Buildings");
        }
    }
}
