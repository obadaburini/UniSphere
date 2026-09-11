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
        builder.Entity<Floor>(e =>
        {
            e.HasIndex(x => new { x.BuildingId, x.FloorNumber }).IsUnique();
            e.HasOne(x => x.Building).WithMany(x => x.Floors).HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Room>(e =>
        {
            e.Property(x => x.RoomNumber).UseCollation("Latin1_General_100_CI_AS");
            e.HasIndex(x => new { x.FloorId, x.RoomNumber }).IsUnique();
            e.HasAlternateKey(x => new { x.Id, x.FloorId });
            e.HasOne(x => x.Floor).WithMany(x => x.Rooms).HasForeignKey(x => x.FloorId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<NavigationNode>(e =>
        {
            e.HasOne(x => x.Floor).WithMany(x => x.NavigationNodes).HasForeignKey(x => x.FloorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Room).WithMany().HasForeignKey(x => new { x.RoomId, x.FloorId }).HasPrincipalKey(x => new { x.Id, x.FloorId }).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_NavigationNode_Position", "[X] BETWEEN 0 AND 1 AND [Y] BETWEEN 0 AND 1"));
        });
        builder.Entity<NavigationEdge>(e =>
        {
            e.HasOne(x => x.FromNode).WithMany().HasForeignKey(x => x.FromNodeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ToNode).WithMany().HasForeignKey(x => x.ToNodeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.FromNodeId, x.ToNodeId }).IsUnique();
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_NavigationEdge_NoSelfConnection", "[FromNodeId] <> [ToNodeId]");
                t.HasCheckConstraint("CK_NavigationEdge_Distance", "[Distance] >= 0");
            });
        });
    }
}
