using Microsoft.EntityFrameworkCore;
using UniSphere.Models.Campus;

namespace UniSphere.Data;

public static class CampusModelConfiguration
{
    public static void ConfigureCampus(this ModelBuilder builder)
    {
        builder.Entity<Building>(e =>
        {
            e.Property(x => x.Code).UseCollation("Latin1_General_100_CI_AS");
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.ReferenceKey).IsUnique().HasFilter("[ReferenceKey] IS NOT NULL");
            e.Ignore(x => x.DisplayCodes);
            e.Property(x => x.OfficialNameConfirmed).HasDefaultValue(true);
            e.Property(x => x.Category).HasDefaultValue("Other");
            e.ToTable(t => t.HasTrigger("TR_Buildings_CodeOwnership"));
            e.ToTable(t => t.HasCheckConstraint("CK_Building_Coordinates", "([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180)"));
        });
        builder.Entity<BuildingCode>(e =>
        {
            e.ToTable(t => t.HasTrigger("TR_BuildingCodes_CodeOwnership"));
            e.Property(x => x.Value).UseCollation("Latin1_General_100_CI_AS");
            e.HasIndex(x => x.Value).IsUnique();
            e.HasIndex(x => new { x.BuildingId, x.SeedKey }).IsUnique().HasFilter("[SeedKey] IS NOT NULL");
            e.HasOne(x => x.Building).WithMany(x => x.AdditionalCodes).HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<BuildingContent>(e =>
        {
            e.HasIndex(x => new { x.BuildingId, x.Name }).IsUnique();
            e.HasIndex(x => new { x.BuildingId, x.SeedKey }).IsUnique().HasFilter("[SeedKey] IS NOT NULL");
            e.HasOne(x => x.Building).WithMany(x => x.Contents).HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<BuildingAlias>(e =>
        {
            e.Property(x => x.Name).UseCollation("Latin1_General_100_CI_AS");
            e.HasIndex(x => new { x.BuildingId, x.Name }).IsUnique();
            e.HasIndex(x => new { x.BuildingId, x.SeedKey }).IsUnique().HasFilter("[SeedKey] IS NOT NULL");
            e.HasOne(x => x.Building).WithMany(x => x.Aliases).HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
