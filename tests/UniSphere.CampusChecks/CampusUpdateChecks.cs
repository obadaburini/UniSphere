using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using UniSphere.Data;
using UniSphere.Models.Campus;

internal static class CampusUpdateChecks
{
    public static async Task RunAsync(ApplicationDbContext db, Action<bool, string> check)
    {
        check(!await db.Buildings.AnyAsync(b => b.Code == "IT" && b.Name == "Faculty of Information Technology"), "Legacy IT building is absent from the migrated database");
        foreach (var (code, name) in new[] { ("ت", "كلية العلوم المساندة"), ("ص", "كلية الصحافة والإعلام"), ("ط", "كلية طب الأسنان"), ("ل", "مبنى كلية الهندسة") })
        {
            check(await db.Buildings.AnyAsync(b => b.Code == code && b.Name == name && b.OfficialNameConfirmed), "Requested building name: " + code);
        }
    }
}
