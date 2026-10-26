using Microsoft.EntityFrameworkCore;
using UniSphere.Models.Campus;

namespace UniSphere.Data;

public static class CampusPathConfiguration
{
    public static void ConfigureCampusPaths(this ModelBuilder builder)
    {
        builder.Entity<CampusEntranceSection>(e =>
        {
            e.ToTable("CampusEntranceSections");
            e.HasKey(x => new { x.CampusEntranceId, x.Code });
            e.HasOne(x => x.CampusEntrance).WithMany(x => x.Sections).HasForeignKey(x => x.CampusEntranceId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<CampusEntrance>(e =>
        {
            e.HasOne(x => x.Building).WithMany().HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.CampusNode).WithMany().HasForeignKey(x => x.CampusNodeId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<CampusNode>(e =>
        {
            e.ToTable("CampusNodes", t => t.HasCheckConstraint("CK_CampusNodes_Coordinates", "[Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180"));
        });
        builder.Entity<CampusEdge>(e =>
        {
            e.Property(x => x.IsStairs).HasDefaultValue(false);
            e.HasOne(x => x.StartNode).WithMany().HasForeignKey(x => x.StartNodeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.EndNode).WithMany().HasForeignKey(x => x.EndNodeId).OnDelete(DeleteBehavior.Restrict);
            // Canonical node ordering makes A-B and B-A one physical segment.
            e.HasIndex(x => new { x.StartNodeId, x.EndNodeId }).IsUnique();
            e.ToTable("CampusEdges", t =>
            {
                t.HasCheckConstraint("CK_CampusEdges_NodeOrder", "[StartNodeId] < [EndNodeId]");
                t.HasCheckConstraint("CK_CampusEdges_Distance", "[DistanceMeters] > 0");
            });
        });
    }
}
