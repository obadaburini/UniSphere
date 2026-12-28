# Admin Campus Management — 29 September 2026

The initial working tree was clean. No commit or push was made. The changes are limited to Admin Campus presentation, category validation, search, map layers and reference-backed record cleanup. Routing services, CampusNodes, CampusEdges, Dijkstra, GPS, voice navigation and route geometry were not edited.

## Category validation

The shared Create/Edit form model contained an obsolete eight-category regular expression. The dropdown already offered fourteen categories, and the current database and seeds used categories excluded by that regex. `Library` therefore appeared as a valid option but failed server validation.

`Models/Campus/CampusCategories.cs` now owns the supported immutable stored-key list and `CampusCategoryAttribute`. Both `Building` and `BuildingFormViewModel` use this validation, and the Razor dropdown enumerates the same list. Required and length validation remain. Unknown values, translated stored values and incorrect casing are rejected. Display labels use SharedResource; stored keys remain English and stable.

Supported keys: Academic, Administration, Student Services, Health, Sports, Food, Transportation, Library, Banking, Religious, Auditorium, Services, Campus Landmark, Other.

All fifteen `CampusPlaceSeeds` destinations, seven directory references, the technical college seed, and all 24 configured-database records were reviewed. Regression checks cover every supported Create/Edit category, rejection of unsupported values, seed categories, dropdown parity, and the selected Library value in both languages.

## Maps and presentation

- Admin Details/Create/Edit reuse the existing Esri World Imagery satellite layer through a small Admin script partial. They do not load the Google street layer or a base-layer selector.
- The shared map initializer also prevents a Google street layer for the Admin walking-path editor. Its paths, controls and editing behavior remain intact. Student behavior remains unchanged.
- Details centers the map on the building, including inactive buildings. Single-building Details omits the directory-wide GPS/reset toolbar; coordinates and Edit remain available.
- Index has a compact header, Add Building action, responsive search, location count and cards. Names are the primary identity; category, status, primary code and Plus Code are secondary metadata.
- Details replaces the oversized hero with a compact information card, grouped actions, coordinates, source Plus Code and creation date. The delete action remains separate.
- Create/Edit share grouped information, map/coordinate, image, status and action sections. Existing image previews are bounded. Upload formats, size enforcement, antiforgery, authorization and action routes remain.
- Styles are scoped under Admin Campus and use existing theme tokens. Mobile buttons wrap/stack, search expands, fields stack and maps fit the available width.
- Numeric coordinate inputs now render invariant values and MVC's `__Invariant` form markers. Browser checks caught and verified the fix for Arabic decimal separators preventing an existing Edit marker from appearing. Coordinate ranges and pair validation remain.

## Search

Client-side filtering operates on the already loaded Admin list, which had no pagination or selected-card state. The controller now includes codes, active aliases and active faculty/content names. Search includes Arabic/English reference names, localized display names and categories, stable codes, additional codes, Plus Codes, aliases and faculties. It normalizes case, whitespace, Arabic tatweel and vowel marks.

Filtering only hides card containers; it preserves data, status badges and Details links. Clearing search restores every card. The search has a visible label, localized placeholder, live result count and explicit no-results state. Razor encodes all search data.

## Existing database review and cleanup

The initial LocalDB audit found nine academic records. The full application configuration points to a separate configured database containing 24 records; that database was audited after a transient availability failure resolved. All 24 Details/Edit controller actions loaded, and all Edit models passed validation.

The requested cleanup was applied to the configured database, using the existing place reference meanings:

| ID | Stored code, preserved | Name | Previous category | Saved category |
|---|---|---|---|---|
| 20 | ZU-BOOKSHOP | متجر الكتب | Student Services | Services |
| 21 | ZU-WOMEN-PRAYER | مصلى الإناث | Student Services | Religious |
| 22 | ZU-MEN-PRAYER | مصلى الذكور | Other | Religious |

All other records retained their category. The full reviewed directory comprises Al-Farouq (two stored wings), Al-Khwarizmi, Engineering, Journalism/Media, Muath Al-Kasasbeh, Dentistry, Supporting Sciences, Technical Intermediate College, Islamic International Arab Bank, Al-Quds Hall, Central Cafeteria, Admissions/Registration/Finance, Economics Cafeteria, Zarki Theater, Sports Hall, Health Center, Presidency, Library, Bookshop, both prayer rooms, the Square and Mosque.

The before/after comparison verified all 24 IDs, names, codes, coordinates and record count were unchanged. Every final category is supported, and a second normalization pass proposes no further changes. No internal code was renamed or recased. A new controller guard also prevents an ordinary metadata edit from uppercasing an unchanged stable code.

The seeder recognizes existing place codes case-insensitively, avoiding duplicate records when older codes use uppercase. Its narrowly scoped normalization repairs code-as-name placeholders and known legacy generic categories using existing references. It preserves custom names, identifiers, existing coordinates, relationships and intentional seed exclusions. No migration is required.

The existing dentistry spelling `كلية طب الاسنان` has a resource alias so it displays in English and in consistent Arabic without changing the stored name.

## Remaining uncertainty and compatibility

No category remains ambiguous after comparison with current seed references. Admissions/Registration/Finance remains Administration, consistent with the project's source data. Bookshop retains its supplied English spelling, and Zarki Theater retains its documented reference name.

Official English names for the two cafeterias, combined admissions destination, sports hall, presidency, library, prayer rooms, square and mosque remain unconfirmed, as documented in `CampusRefinementReview.md`. Their labels are descriptive translations. `OfficialNameConfirmed` was not promoted. Shared Plus Codes for the cafeteria/admissions/health-center group and the prayer-room pair were preserved; these are source centers, not newly verified entrances.

Stable keys can participate in seeding, route identities and references. For that reason mixed code casing remains visible as secondary metadata. No keys, links or coordinates were changed to make their formatting look uniform.

## Verification

| Check | Result |
|---|---|
| Main project and Campus check project build | 0 errors, 0 warnings |
| Final Campus suite in disposable LocalDB | 502 checks passed; fixture transaction rolled back and temporary database removed |
| Compiled Razor/UI suite | 196 checks passed |
| New Admin browser suite | 528 checks passed |
| Existing walking-path browser suite | 73 checks passed |
| Configured database audit | All 24 records valid; all Details/Edit actions load |
| Post-cleanup database comparison | Codes, names, coordinates and count preserved; cleanup idempotent |

The Admin browser suite serves real compiled Razor and production scripts with real Leaflet in headless Chrome. It checks Index, Details, Create and Edit at 390px, 768px and 1440px, in English/LTR and Arabic/RTL, with both light and dark themes. It verifies no horizontal overflow, theme surfaces, all requested search types, no-results state, unchanged Details links, dropdown values, antiforgery fields, inactive markers, satellite-only layers, no layer selector, zoom, map clicks and coordinate clearing. Desktop Create/Index and mobile Arabic Details screenshots were visually inspected. Existing walking-path tests verify path selection, saving, deletion, Student behavior and Admin satellite layers.

Browser artifacts are in the local temporary `unisphere-ui-render` and `unisphere-admin-review-WMANFD` directories. No screenshots were supplied with the pasted request; visual review used the existing project theme and generated browser screenshots.

Manual follow-up: authenticated smoke testing on the deployed/running application after these source changes are deployed, especially real-device touch interaction and real satellite-network failures. The browser fixture does not authenticate against the deployed site or submit production forms. Image persistence/security is covered by server checks; actual-device file pickers still merit a manual check. No application deployment or restart was performed.

## Files changed

- `UniSphere/Models/Campus/CampusCategories.cs` — shared keys and validation attribute (new).
- `UniSphere/Models/Campus/CampusEntities.cs` — entity category validation.
- `UniSphere/ViewModels/Campus/CampusViewModels.cs` — shared form category validation.
- `UniSphere/Services/AdminCampusPresentation.cs` — display/search enrichment and reference-backed cleanup (new).
- `UniSphere/Data/ZarqaCampusSeeder.cs` — legacy matching and normalization.
- `UniSphere/Areas/Admin/Controllers/CampusController.cs` — search data loading and stable code preservation.
- `UniSphere/Areas/Admin/Views/Campus/Index.cshtml` — directory cards and search.
- `UniSphere/Areas/Admin/Views/Campus/BuildingDetails.cshtml` — compact details and satellite map.
- `UniSphere/Areas/Admin/Views/Campus/BuildingForm.cshtml` — shared grouped Create/Edit form.
- `UniSphere/Areas/Admin/Views/Campus/_ViewImports.cshtml` — localizer injection.
- `UniSphere/Areas/Admin/Views/Campus/_AdminMapScripts.cshtml` — Admin Leaflet dependencies (new).
- `UniSphere/wwwroot/css/admin.css` — scoped responsive styles.
- `UniSphere/wwwroot/js/admin-campus-search.js` — local filtering (new).
- `UniSphere/wwwroot/js/building-location-picker.js` — satellite layer and localized messages.
- `UniSphere/wwwroot/js/campus-map-layers.js` — satellite-only option and Admin guard.
- `UniSphere/wwwroot/js/campus-map.js` — single-building Admin centering and optional toolbar.
- `UniSphere/wwwroot/js/campus-upload.js` — localized upload messages.
- `UniSphere/Resources/SharedResource.resx` and `SharedResource.ar.resx` — bilingual labels.
- `tests/UniSphere.CampusChecks/AdminCampusChecks.cs` — category/data/controller checks and audit/repair command (new).
- `tests/UniSphere.CampusChecks/Program.cs` — register checks and audit command.
- `tests/UniSphere.CampusChecks/UiRenderChecks.cs` — bilingual Admin render fixtures and dropdown checks.
- `tests/UniSphere.CampusChecks/admin-campus-browser-checks.cjs` — responsive/search/map regressions (new).
- `docs/AdminCampusManagementReport.md` — this report (new).

Reproduce the read-only configured-data audit with `dotnet run --project tests/UniSphere.CampusChecks -- --admin-campus-audit`. Adding `--repair` applies the narrow normalization rules; it is a database write. `UNISPHERE_CHECK_CONNECTION` explicitly overrides the configured connection when needed.
