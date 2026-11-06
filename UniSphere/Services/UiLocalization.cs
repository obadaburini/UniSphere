using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Localization;

namespace UniSphere.Services;

public static class UiLocalization
{
    public static IServiceCollection AddUniSphereLocalization(this IServiceCollection services)
    {
        services.AddLocalization(options => options.ResourcesPath = "Resources");
        services.Configure<RequestLocalizationOptions>(options =>
        {
            options.SetDefaultCulture("en").AddSupportedCultures("en", "ar").AddSupportedUICultures("en", "ar");
            options.RequestCultureProviders = [new CookieRequestCultureProvider(), new AcceptLanguageHeaderRequestCultureProvider()];
        });
        return services;
    }

    // Translate display fields only. IDs, coordinates, grouping and persisted data remain canonical.
    public static CampusDestination Localize(this CampusDestination destination, IStringLocalizer<SharedResource> text) =>
        destination with { Name = text[destination.Name], Colleges = destination.Colleges
            .Select(c => c with { Name = text[c.Name] }).ToList(), Services = string.Join(" · ",
            destination.Services.Split(" · ", StringSplitOptions.RemoveEmptyEntries).Select(s => text[s].Value)) };
}
