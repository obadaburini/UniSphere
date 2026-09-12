using Microsoft.EntityFrameworkCore;
using UniSphere.Models.LostAndFound;

namespace UniSphere.Data;

public static class LostAndFoundModelConfiguration
{
    public static void ConfigureLostAndFound(this ModelBuilder builder)
    {
        builder.Entity<SecurityOffice>().HasIndex(x => x.Name).IsUnique();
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
