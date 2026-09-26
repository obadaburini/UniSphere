# UniSphere bilingual UI and theme refactor

Completed locally on 2026-09-26. No commit, push, merge, branch switch, schema change, production data write, new secret, or external navigation link was introduced.

## Localization and direction

ASP.NET Core `AddLocalization`, `RequestLocalizationOptions`, `UseRequestLocalization`, `IStringLocalizer<SharedResource>` and MVC data annotation localization now support `en` and `ar`. `Resources/SharedResource.resx` is the English fallback; `Resources/SharedResource.ar.resx` contains Arabic translations. The same resources supply client-side messages through an HTML-safe serialized JSON catalog and `window.uiText`.

The shared EN/AR control posts to `Culture/Set` with antiforgery protection. It accepts only the two supported cultures, saves the standard culture cookie for one year, and keeps the local path and query string, including a Navigator building and room. Nonlocal return URLs fall back to `/`. Cookie preference takes precedence over the browser's language header.

The document sets real `lang` and `dir` attributes. Logical spacing, grid direction, dropdowns, form controls, directional arrows, footer, and responsive navigation follow RTL. The map's geographic canvas remains LTR; its surrounding UI and popups support Arabic. Arabic uses Tahoma / Segoe UI / Arial rather than requiring an external font service.

Translations cover the shared shell, Home, Directory, Navigator and navigation messages, Account screens, Lost & Found screens, common validation, and secondary campus views. Campus display-name translations preserve the original database text, IDs, grouping, building codes, coordinates and search aliases.

## Theme and shared shell

`wwwroot/css/theme.css` defines semantic tokens for backgrounds, surfaces, text, borders, shadows, blue/teal/orange/purple accents, and compatibility aliases for existing CSS. Light mode uses white and soft blue; dark mode uses navy/slate surfaces. Legacy global teal overrides were removed from `site.css`.

`theme-init.js` executes before styles to choose the stored `unisphere-theme` preference or the system `prefers-color-scheme`. `preferences.js` changes the theme immediately, maintains the toggle's pressed state, follows system changes without a saved preference, synchronizes other tabs, and tolerates restricted browser storage.

The navbar retains actual modules, role checks, the Transportation feature flag, and POST logout. Campus offers Directory and Navigator. The footer is translated and themed. Keyboard focus, labeled controls, reduced motion, and responsive collapse are supported.

## Reference-based pages

| Page | Result |
| --- | --- |
| Home | Large UniSphere identity and university gate photograph, general Get Started / Explore Services actions, smaller cards for real modules, university section, concise platform information. No fictional announcements, events, statistics or social links. |
| Directory | Photographic hero/search, responsive four-column building cards, faculty lists, original Arabic codes, varied accents, and one internal navigation CTA per physical destination. Existing canonical grouping and search are reused. |
| Navigator | Destination dropdown and optional room in a side panel, embedded map beside it on desktop, stacked panels on mobile, location controls, selection/floor guidance, walking metrics, clear actions, and room-number guidance. Directory links preselect the building. |

Room numbers retain the existing convention: 105 / 205 / 315 indicate first / second / third floor, including Arabic numeral input. Directions terminate at the building or nearby saved campus path, not an invented classroom location. Routing, manual origins, browser location and stored walking paths retain their existing implementation.

## Assets and map appearance

Reused only the existing local files under `wwwroot/images/campus/`: `zarqa-university-gate.jpg`, `zarqa-campus-view.jpg`, and `farouq-building.jpg`. Provenance remains documented in [SOURCES.md](../UniSphere/wwwroot/images/campus/SOURCES.md). Farouq uses its verified building photograph. Other cards explicitly identify the shared image as a general campus photograph. No reference screenshot was repurposed as a campus asset; no generated building image or invented official logo was used. The existing UniSphere U mark was retained.

Google Maps remains embedded, with its existing configuration and satellite fallback. UniSphere panels, controls and popups follow the theme. The Google base layer and satellite imagery retain their native appearance; dynamic dark styling of the provider's base map was deliberately left unchanged. The browser matrix uses the existing fallback imagery and isolated route fixtures, so it does not certify a live Google API key or billing setup.

## Validation

| Check | Result |
| --- | --- |
| `dotnet clean UniSphere/UniSphere.csproj` | Passed, zero warnings/errors |
| `dotnet build UniSphere/UniSphere.csproj` | Passed, zero warnings/errors |
| Campus checks | 77 passed |
| Razor rendering and real culture HTTP checks | 157 passed |
| Browser language/theme/responsive matrix | 560 passed |
| Preference/system-theme/storage checks | 11 passed |
| Walking-path checks with `--isolated-localdb` | 93 passed |
| Lost & Found isolated regression checks | 290 passed |
| Changed JavaScript syntax and `git diff --check` | Passed |

The browser matrix covers English/Arabic × light/dark at 390, 768, 1024 and 1440 pixels for Home, Directory, Navigator, Login, Register, Lost & Found, and its edit form. It checks overflow, responsive navigation, the seven reference buildings, loaded local images, localized floor guidance, embedded routes/metrics, query preselection, Arabic numerals, clearing, and theme persistence. Desktop/mobile screenshots of the three reference pages were inspected and used to correct legacy color conflicts and spacing.

The culture HTTP checks verify cookie persistence, local return/query preservation, unsupported culture rejection, external redirect rejection, and antiforgery. Existing role, feature flag, grouping, coordinate, data protection and Lost & Found workflow checks remain intact. Test databases are temporary and isolated from the application database.

NuGet and LocalDB needed execution outside the restricted sandbox. Initial sandbox network/database failures were resolved; final checks above passed. The Lost & Found first-field assertion now scopes itself to the report form because the shared navbar also contains a language form; the original assertion was retained.

Reproduce:

```powershell
dotnet run --project tests/UniSphere.CampusChecks -- --ui-render
node tests/UniSphere.CampusChecks/redesign-visual-checks.cjs
node tests/UniSphere.CampusChecks/preferences-checks.cjs
dotnet run --project tests/UniSphere.CampusChecks
dotnet run --project tests/UniSphere.CampusPathChecks -- --isolated-localdb
dotnet run --project tests/UniSphere.LostAndFoundChecks
```

Browser screenshots are generated under `%TEMP%/unisphere-redesign-review-*`; Razor fixtures under `%TEMP%/unisphere-ui-render`. No production startup/seeding is required for the visual checks.

## Remaining limits

- Official building-specific exterior images are not available for every destination; those cards use labeled general campus imagery.
- User-entered descriptions, arbitrary administrator-created names, and third-party/provider messages are not machine translated. Unknown resource keys retain their original text. Some less-common Identity/provider errors may therefore remain English.
- Admin and disabled Transportation management content was not comprehensively translated or redesigned. Their shared navbar/footer/theme participates, and existing access rules and feature flags remain intact.
- The live Google provider, real GPS accuracy, and physical on-campus arrival were not field-tested. Browser checks validate the UI/routing integration using controlled fixtures; separate database tests validate stored path behavior.

## Files created

- `UniSphere/SharedResource.cs`
- `UniSphere/Resources/SharedResource.resx`
- `UniSphere/Resources/SharedResource.ar.resx`
- `UniSphere/Services/UiLocalization.cs`
- `UniSphere/Controllers/CultureController.cs`
- `UniSphere/wwwroot/css/theme.css`
- `UniSphere/wwwroot/css/campus-directory.css`
- `UniSphere/wwwroot/js/theme-init.js`
- `UniSphere/wwwroot/js/preferences.js`
- `tests/UniSphere.CampusChecks/preferences-checks.cjs`
- `docs/BilingualThemeRedesign.md`

## Files modified

- Startup: `UniSphere/Program.cs`.
- Controllers: `AccountController.cs`, `CampusController.cs`, `LostAndFoundController.cs` (presentation/localized messages only).
- Account models: `LoginViewModel.cs`, `RegisterViewModel.cs` (display metadata).
- Shared views: `_ViewImports.cshtml`, `Shared/_Layout.cshtml`, `Shared/_CampusNav.cshtml`, `Shared/_BackLink.cshtml`.
- Home: `Views/Home/Index.cshtml`.
- Account views: `AccessDenied.cshtml`, `Login.cshtml`, `Register.cshtml`, `_AccountIntro.cshtml`.
- Campus views: `Building.cshtml`, `Directory.cshtml`, `Floor.cshtml`, `Location.cshtml`, `Map.cshtml`, `Reference.cshtml`, `_CampusWalkingRoute.cshtml`, `_FloorPlan.cshtml`, `_Map.cshtml`, `_NavigatorAction.cshtml`, `_RoutePreview.cshtml`.
- Lost & Found views: `Details.cshtml`, `Form.cshtml`, `Index.cshtml`.
- Existing styles: `wwwroot/css/home.css`, `wwwroot/css/site.css`.
- Existing scripts: `campus-finder.js`, `campus-map-layers.js`, `campus-map.js`, `campus-routing.js`, `floor-plan.js`, `lost-and-found.js`.
- Tests: `UniSphere.CampusChecks/UiRenderChecks.cs`, `UniSphere.CampusChecks/redesign-visual-checks.cjs`, `UniSphere.CampusPathChecks/Program.cs`, `UniSphere.LostAndFoundChecks/Program.cs`.
