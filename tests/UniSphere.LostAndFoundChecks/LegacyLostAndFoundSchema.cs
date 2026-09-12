using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using UniSphere.Data;

// The reconciliation migration targets tables created by legacy migrations that
// are present in the real database history but absent from this checkout.
internal static class LegacyLostAndFoundSchema
{
    public static async Task CreateAsync(ApplicationDbContext db)
    {
        if (!db.Database.GetDbConnection().Database.StartsWith("UniSphereLostAndFoundChecks_", StringComparison.Ordinal))
            throw new InvalidOperationException("Legacy schema setup is restricted to isolated test databases.");

        await db.GetService<IMigrator>().MigrateAsync("20260912054622_UpdateCampusNamesAndRemoveLegacyIT");
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE [SecurityOffices] (
                [Id] int IDENTITY NOT NULL CONSTRAINT [PK_SecurityOffices] PRIMARY KEY,
                [Name] nvarchar(120) NOT NULL);
            CREATE TABLE [LostAndFoundItems] (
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
                    FOREIGN KEY ([SecurityOfficeId]) REFERENCES [SecurityOffices] ([Id]),
                CONSTRAINT [FK_LostAndFoundItems_AspNetUsers_UserId]
                    FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]));
            CREATE UNIQUE INDEX [IX_SecurityOffices_Name] ON [SecurityOffices] ([Name]);
            CREATE INDEX [IX_LostAndFoundItems_CardOwnerUniversityNumber] ON [LostAndFoundItems] ([CardOwnerUniversityNumber]);
            CREATE INDEX [IX_LostAndFoundItems_SecurityOfficeId] ON [LostAndFoundItems] ([SecurityOfficeId]);
            CREATE INDEX [IX_LostAndFoundItems_StudentUniversityNumber] ON [LostAndFoundItems] ([StudentUniversityNumber]);
            CREATE INDEX [IX_LostAndFoundItems_UserId_Status] ON [LostAndFoundItems] ([UserId], [Status]);
            """);
    }
}
