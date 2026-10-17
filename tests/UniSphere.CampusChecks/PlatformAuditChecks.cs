using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using UniSphere.Models.LostAndFound;
using UniSphere.Services;
using UniSphere.ViewModels.Account;
using UniSphere.ViewModels.Campus;

internal static class PlatformAuditChecks
{
    public static async Task RunAsync()
    {
        void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException(name);
            Console.WriteLine("PASS: " + name);
        }
        Check(new RegisterViewModel { StudentId = "202301895", Email = "student@example.invalid" }.Email == "student@example.invalid", "Registration stores a separate entered email");
        Check(StudentEmail.Number("202301895@zu.edu.jo") == "202301895", "Canonical student email parses numeric ID");
        Check(StudentEmail.Number("202301895@edu.zu.jo") == "202301895", "Legacy student email still parses numeric ID");
        foreach (var email in new[] { "202301895@gmail.com", "202301895@zu.edu.jo.evil", "202301895@edu.zu.jo.evil", "202301895@student.edu", "abc@zu.edu.jo" })
            Check(StudentEmail.Number(email) == null, "Reject invalid student email domain/local part: " + email);
        foreach (var input in new[] { "", "abc", "2023x", "2023@edu.zu.jo", "١٢٣", "123\n", " 123", new string('1', 65) })
        {
            var model = new RegisterViewModel { FullName = "Student", StudentId = input, Email = "student@example.invalid", Password = "Test123!", ConfirmPassword = "Test123!" };
            Check(!Validator.TryValidateObject(model, new ValidationContext(model), [], true), "Task 4: reject invalid ID " + input.Replace("\n", "\\n"));
        }
        var collection = new ServiceCollection().AddLogging().AddUniSphereLocalization();
        collection.AddControllersWithViews();
        using var services = collection.BuildServiceProvider();
        var controller = new UniSphere.Controllers.AccountController(null!, null!, null!, null!) { ControllerContext = new() { HttpContext = new DefaultHttpContext { RequestServices = services } } };
        Check(await controller.Register(new() { StudentId = "123abc" }) is ViewResult && !controller.ModelState.IsValid, "Task 4: direct server action rejects nonnumeric ID before Identity access");
        Check(StudentEmail.Number("202301183@edu.zu.jo") == "202301183" && StudentEmail.Number("202301183@zu.edu.jo") == "202301183", "Task 4: new and legacy account emails supported in Lost & Found");
        var points = new[] { new CampusPathNodeDto(1, 0, 0), new CampusPathNodeDto(2, .001, 0), new CampusPathNodeDto(3, .001, .001), new CampusPathNodeDto(4, .002, .001) };
        var steps = CampusRouteGuidance.Create(points, new[] { 80d, 40d, 30d });
        Check(steps.Sum(s => s.DistanceMeters) == 150 && steps.Select(s => s.StartDistanceMeters).SequenceEqual(new[] { 0d, 80d, 120d }), "Task 6: step lengths use routed edge weights, total 150m");
        Check(steps.Select(s => s.Maneuver).SequenceEqual(new[] { "continue", "right", "left" }), "Task 6: routed path provides right and left steps");
        var route = new CampusRouteDto("building-1", "Fixture", 1, 4, points, [1, 2, 3], 150, 0) { Steps = steps };
        Check(Math.Abs(route.DurationSeconds - 150 / 1.4) < .001 && route.GuidanceSource == "saved-campus-walking-graph", "Task 6: duration is explicitly a walking-speed estimate");
        var items = new[] {
            new LostAndFoundItem { Id = 1, IsUniversityCard = true, CreatedAt = new(2026,1,1), StudentUniversityNumber = "202301183" },
            new LostAndFoundItem { Id = 2, IsUniversityCard = false, CreatedAt = new(2026,1,2), StudentUniversityNumber = "202301183" },
            new LostAndFoundItem { Id = 3, IsUniversityCard = true, CreatedAt = new(2026,1,3), StudentUniversityNumber = "202399999" }
        }.AsQueryable();
        var filter = UniSphere.Areas.Admin.Controllers.LostAndFoundController.FilterAndSort;
        Check(filter(items,null,"all","newest").Select(x=>x.Id).SequenceEqual(new[]{3,2,1}), "Task 9: all, newest first");
        Check(filter(items,null,"all","oldest").Select(x=>x.Id).SequenceEqual(new[]{1,2,3}), "Task 9: all, oldest first");
        Check(filter(items,null,"cards","newest").Select(x=>x.Id).SequenceEqual(new[]{3,1}), "Task 9: cards only");
        Check(filter(items,null,"items","oldest").Single().Id == 2, "Task 9: noncards only");
        Check(filter(items,"202301183","cards","oldest").Single().Id == 1, "Task 9: search and filters compose");
        Check(filter(items,"3","cards","oldest").Any(x=>x.Id==3), "Task 9: item ID search preserved");
        Console.WriteLine("Platform backend audit checks passed.");
    }
}
