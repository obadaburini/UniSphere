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
        var adminForm = new UniSphere.ViewModels.Admin.AdminUserForm { FullName = "Review", Email = new string('a', 245) + "@example.test", Password = "Test123!", Responsibility = "CampusAdmin" };
        Check(!Validator.TryValidateObject(adminForm, new ValidationContext(adminForm), [], true), "Administrator email cannot exceed the Identity column length");
        adminForm.Email = "review@example.test";
        Check(Validator.TryValidateObject(adminForm, new ValidationContext(adminForm), [], true), "Administrator form retains valid email addresses");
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
        await using var navigationDb = new UniSphere.Data.ApplicationDbContext(new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<UniSphere.Data.ApplicationDbContext>().Options);
        foreach (var role in new[] { "Student", "Driver" })
        {
            var http = new DefaultHttpContext { User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                new[] { new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, role) }, "Fixture")) };
            var view = new ViewResult { ViewData = new Microsoft.AspNetCore.Mvc.ViewFeatures.ViewDataDictionary(
                new Microsoft.AspNetCore.Mvc.ModelBinding.EmptyModelMetadataProvider(), new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary()) };
            var context = new Microsoft.AspNetCore.Mvc.Filters.ResultExecutingContext(new ActionContext(http, new(), new()), [], view, new object());
            var continued = false;
            await new NavigationReviewFilter(navigationDb).OnResultExecutionAsync(context, () =>
            {
                continued = true;
                return Task.FromResult(new Microsoft.AspNetCore.Mvc.Filters.ResultExecutedContext(context, [], view, context.Controller));
            });
            Check(continued && view.ViewData["LostFoundNeedsReview"] is false && view.ViewData["MaintenanceNeedsReview"] is false,
                role + " navigation bypasses administrator review queries without a database provider");
        }
        var collection = new ServiceCollection().AddLogging().AddUniSphereLocalization();
        collection.AddControllersWithViews();
        using var services = collection.BuildServiceProvider();
        Microsoft.AspNetCore.Identity.IdentityError[] IdentityErrors(Microsoft.AspNetCore.Identity.IdentityErrorDescriber describer) => [
            describer.DefaultError(), describer.ConcurrencyFailure(), describer.PasswordMismatch(), describer.InvalidToken(),
            describer.InvalidEmail("review@example.test"), describer.InvalidUserName("review"), describer.DuplicateEmail("review@example.test"), describer.DuplicateUserName("review"),
            describer.PasswordTooShort(9), describer.PasswordRequiresUniqueChars(3), describer.PasswordRequiresNonAlphanumeric(),
            describer.PasswordRequiresDigit(), describer.PasswordRequiresLower(), describer.PasswordRequiresUpper() ];
        var defaultErrors = IdentityErrors(new Microsoft.AspNetCore.Identity.IdentityErrorDescriber());
        var identityText = services.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<UniSphere.SharedResource>>();
        var previousCulture = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            foreach (var culture in new[] { "en", "ar" })
            {
                System.Globalization.CultureInfo.CurrentUICulture = new(culture);
                var localizedErrors = IdentityErrors(new LocalizedIdentityErrorDescriber(identityText));
                Check(localizedErrors.Select(error => error.Code).SequenceEqual(defaultErrors.Select(error => error.Code)), culture + " localized Identity errors retain their machine-readable codes");
                Check(localizedErrors.All(error => !string.IsNullOrWhiteSpace(error.Description) && !error.Description.Contains("{0}")), culture + " Identity messages resolve their resources and formatting");
                if (culture == "ar") Check(localizedErrors.All(error => error.Description.Any(character => character is >= '\u0600' and <= '\u06ff')), "All supported Identity errors provide Arabic feedback");
                Check(localizedErrors[8].Description.Contains("9") && localizedErrors[9].Description.Contains("3"), culture + " password feedback uses the configured length and uniqueness parameters");
            }
        }
        finally { System.Globalization.CultureInfo.CurrentUICulture = previousCulture; }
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
