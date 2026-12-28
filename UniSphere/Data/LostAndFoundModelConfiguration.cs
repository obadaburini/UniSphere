using Microsoft.EntityFrameworkCore;
using UniSphere.Models.LostAndFound;

namespace UniSphere.Data;

public static class LostAndFoundModelConfiguration
{
    public static void ConfigureLostAndFound(this ModelBuilder builder)
    {
        builder.Entity<SecurityOffice>().HasIndex(x => x.Name).IsUnique();
        builder.Entity<SecurityOffice>().ToTable(t => t.HasCheckConstraint("CK_SecurityOffices_Location",
            "([Latitude] IS NULL AND [Longitude] IS NULL AND [IsActive] = 0) OR " +
            "([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180)"));
        builder.Entity<LostAndFoundItem>(entity =>
        {
            entity.HasOne(x => x.SecurityOffice).WithMany(x => x.Items)
                .HasForeignKey(x => x.SecurityOfficeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.UserId, x.Status });
            entity.HasIndex(x => x.StudentUniversityNumber);
            entity.HasIndex(x => x.CardOwnerUniversityNumber);
        });
    }
}
