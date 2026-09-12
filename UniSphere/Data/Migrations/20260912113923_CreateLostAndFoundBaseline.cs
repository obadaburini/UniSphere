using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniSphere.Data.Migrations;

/// <summary>
/// Restores the missing prerequisite of the already-shared RestoreLostAndFound
/// migration. Its ID deliberately sorts immediately before that migration.
/// Existing team databases may already contain these legacy tables.
/// </summary>
public partial class CreateLostAndFoundBaseline : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'[dbo].[SecurityOffices]', N'U') IS NULL
            BEGIN
                CREATE TABLE [dbo].[SecurityOffices] (
                    [Id] int IDENTITY NOT NULL CONSTRAINT [PK_SecurityOffices] PRIMARY KEY,
                    [Name] nvarchar(120) NOT NULL);
                CREATE UNIQUE INDEX [IX_SecurityOffices_Name]
                    ON [dbo].[SecurityOffices] ([Name]);
            END;

            IF OBJECT_ID(N'[dbo].[LostAndFoundItems]', N'U') IS NULL
            BEGIN
                CREATE TABLE [dbo].[LostAndFoundItems] (
                    [Id] int IDENTITY NOT NULL CONSTRAINT [PK_LostAndFoundItems] PRIMARY KEY,
                    [ImagePath] nvarchar(250) NOT NULL,
                    [Description] nvarchar(2000) NULL,
                    [FoundLocation] nvarchar(200) NOT NULL,
                    [SecurityOfficeId] int NOT NULL,
                    [StudentUniversityNumber] nvarchar(32) NOT NULL,
                    [UserId] nvarchar(450) NOT NULL,
                    [Status] int NOT NULL,
                    [CreatedAt] datetime2 NOT NULL,
                    [UpdatedAt] datetime2 NULL,
                    [RowVersion] rowversion NOT NULL,
                    [IsUniversityCard] bit NOT NULL,
                    [CardOwnerFaculty] nvarchar(200) NULL,
                    [CardOwnerName] nvarchar(200) NULL,
                    [CardOwnerUniversityNumber] nvarchar(9) NULL,
                    CONSTRAINT [FK_LostAndFoundItems_SecurityOffices_SecurityOfficeId]
                        FOREIGN KEY ([SecurityOfficeId]) REFERENCES [dbo].[SecurityOffices] ([Id]),
                    CONSTRAINT [FK_LostAndFoundItems_AspNetUsers_UserId]
                        FOREIGN KEY ([UserId]) REFERENCES [dbo].[AspNetUsers] ([Id]));
                CREATE INDEX [IX_LostAndFoundItems_CardOwnerUniversityNumber]
                    ON [dbo].[LostAndFoundItems] ([CardOwnerUniversityNumber]);
                CREATE INDEX [IX_LostAndFoundItems_SecurityOfficeId]
                    ON [dbo].[LostAndFoundItems] ([SecurityOfficeId]);
                CREATE INDEX [IX_LostAndFoundItems_StudentUniversityNumber]
                    ON [dbo].[LostAndFoundItems] ([StudentUniversityNumber]);
                CREATE INDEX [IX_LostAndFoundItems_UserId_Status]
                    ON [dbo].[LostAndFoundItems] ([UserId], [Status]);
            END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // This migration can adopt tables belonging to previously shared legacy
        // migrations. Dropping them here could destroy data it did not create.
        throw new System.NotSupportedException(
            "The LostAndFound baseline cannot be rolled back safely on adopted legacy databases. Restore a database backup when reverting this baseline.");
    }
}
