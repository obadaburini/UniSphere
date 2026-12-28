# Reference review — 26 September 2026

The checkout already contained the bilingual/theme refactor described in [BilingualThemeRedesign.md](BilingualThemeRedesign.md). This pass inspected and reused that implementation, refined Navigator against the supplied screenshot, and reran validation. Only the Navigator screenshot was supplied in this request; separate Home and Directory references were not available.

## Architecture and page coverage

1. **Localization:** existing ASP.NET Core `AddLocalization`, request localization middleware, shared `IStringLocalizer`, MVC validation resources, and serialized client-side messages are retained.
2. **Cultures:** English (`en`) and Arabic (`ar`). The antiforgery-protected language form saves a culture cookie and retains local paths and query parameters.
3. **Resources:** existing `Resources/SharedResource.resx` and `Resources/SharedResource.ar.resx` supply all text introduced by this pass. No additional resource file was needed.
4. **RTL:** actual document `lang`/`dir`, logical positioning, mirrored directional arrows, and Arabic-compatible system fonts. The new banner reverses its gradient without mirroring the campus photograph. Geographic map coordinates remain unchanged.
5. **Theme:** existing semantic CSS tokens cover light surfaces and navy/slate dark surfaces, including the new result tiles, guide, and route overlay.
6. **Persistence:** early `theme-init.js` applies saved localStorage preference or system theme before styles; `preferences.js` updates immediately and handles storage restrictions.
7. **Navbar/footer:** existing localized shared shell, EN/AR control, sun/moon toggle, account controls, Campus dropdown, and feature-gated modules are retained and tested.
8. **Home:** retained the unified UniSphere hero, general CTAs, secondary real-service cards, and university section; included in the browser matrix.
9. **Directory:** retained one card per physical destination, localized faculties, Arabic codes, local photographs, and internal building-ID preselection; included in the browser matrix.
10. **Navigator:** added a photographic campus heading and back link, prominent search icon, green selected-destination card, live building-code/floor tiles, compact desktop route overlay, and room-guide/action cards. Tablets/mobile stack the route below the map. All existing destination/location/start/clear IDs and routing events are preserved. Optional rooms provide convention-based floor guidance without claiming that a classroom exists.
11. **Assets:** reused `zarqa-campus-view.jpg` in the banner. Existing Home/Directory assets remain `zarqa-university-gate.jpg`, `zarqa-campus-view.jpg`, and verified `farouq-building.jpg`. See [image provenance](../UniSphere/wwwroot/images/campus/SOURCES.md). Other building cards explicitly label general campus photos.
12. **Dark map:** application-owned map panels and controls are themed; Google/satellite imagery retains provider appearance. No API configuration, coordinates, provider adapter, or route algorithm was changed. Browser checks use satellite fallback and controlled routing fixtures, not a live Google API certification.

## Files in this pass

Created:

- `UniSphere/wwwroot/css/navigator.css`
- `docs/NavigatorReferenceReview.md`

Modified:

- `UniSphere/Views/Campus/Map.cshtml`
- `UniSphere/wwwroot/js/campus-finder.js`
- `tests/UniSphere.CampusChecks/redesign-visual-checks.cjs`: verify localized result tiles and clearing; wait for document readiness and asynchronous preselection instead of short fixed delays.
- `tests/UniSphere.CampusChecks/VerifiedCoordinateChecks.cs`: supply localization request services to the directly instantiated controller, matching the existing application setup.

## Validation and limits

`dotnet clean UniSphere/UniSphere.csproj` and `dotnet build UniSphere/UniSphere.csproj --no-restore` passed with zero warnings and zero errors. All 157 compiled Razor/culture HTTP checks and 11 preference checks passed. JavaScript syntax and Git whitespace checks passed. Browser review covers Home, Directory, Navigator, Lost & Found list/form, Login, and Register in both languages and themes at 390, 768, 1024, and 1440 pixels. Screenshots were inspected for desktop composition and Arabic dark mobile layout.

The first browser runs exposed fixed-delay races; the test now waits for real page readiness/preselection while retaining assertions. The full Campus suite exposed a missing localization service in its controller fixture, which was corrected without changing application business logic.

Final results:

| Check | Result |
| --- | --- |
| Clean / build | Passed; 0 warnings, 0 errors |
| Razor rendering and culture HTTP checks | 157 passed |
| Browser language/theme/responsive matrix | 688 passed |
| System theme, persistence, restricted storage | 11 passed |
| Campus regression suite with disposable LocalDB | 212 passed; fixture transaction rolled back |
| JavaScript syntax / Git whitespace | Passed |

Final browser screenshots: `%TEMP%/unisphere-redesign-review-TLA1p6`. Execution logs are in ignored `artifacts/navigator-visual-checks.log` and `artifacts/navigator-campus-checks.log`. The Campus suite includes Identity login/register/logout, Admin operations, grouping, coordinate preservation, and routing regressions. The browser suite includes Lost & Found list/form and authentication views. The separate full Lost & Found and walking-network suites were not rerun in this presentation-only pass.

No production startup/seeding or shared database write was performed. Database checks use the existing disposable LocalDB fixture. No commit, push, merge, branch switch, new secret, invented campus data, external Maps handoff, or generated campus photograph was introduced.

Remaining limits: separate Home/Directory reference images were unavailable; building-specific photographs are unavailable for several destinations; user-entered content and some uncommon provider errors remain untranslated; real GPS accuracy and live Google provider setup require field/environment validation. Admin and disabled Transportation content retain their existing scope.
