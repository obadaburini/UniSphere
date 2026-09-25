# Home and Campus redesign — 25 September 2026

## Architecture and data safety

Previously, students encountered Room Finder, a room-list page, Directory, Map, repeated faculty options, building details and external Google Maps actions. The checkout's actual map implementation was Leaflet with Esri satellite tiles and an existing saved-path routing engine; it did not contain an embedded Google Maps JavaScript integration.

The primary student experience is now **Campus Directory** and **Campus Navigator**. Home, the Campus menu, footer and campus tabs use these two destinations. `/Campus/FindRoom` redirects to Navigator, retaining the code and optional room number. `/Campus/Index` redirects to Directory or Navigator when a building ID is supplied. Existing building/floor/room detail routes and Admin editing remain compatible.

A read-only inspection of the configured Azure database found nine building rows, including Farouq A and B, and zero room rows. The student projection returns eight destinations: the seven requested groups plus the already-existing Technical College (ز). The initial Azure connection reported temporary unavailability; a subsequent inspection succeeded. No shared database writes, migrations or application startup seeding were performed during this work.

`Building.AdditionalCodes` and `Building.Contents` already represent multiple codes and faculties. No schema migration was necessary. Fresh seeding now gives Farouq A/B one building, as with Khwarizmi D/H. The old code that split Farouq during startup has been removed. Seeding fills missing coordinate pairs and preserves existing coordinates, IDs, images, room/floor ownership and intentional Admin exclusions.

Existing Farouq B database records are **retained**, including their coordinates and dependencies. The shared physical-destination projection groups A/B and selects the canonical A record (currently ID 1, 32.060526, 36.156108). The legacy B row (currently ID 9, 32.059900, 36.155890) is neither deleted nor rewritten. Links with that old ID resolve to the same canonical destination. Khwarizmi D/H similarly resolves to its D record (currently ID 2, 32.058942, 36.155241). This is a compatibility projection, not a destructive physical merge of database rows.

## Final requested groups

| Physical destination | Codes | Faculties |
| --- | --- | --- |
| مبنى الفاروق | أ / ب | كلية الآداب، كلية الشريعة، كلية العلوم التربوية، كلية تكنولوجيا المعلومات |
| مبنى الخوارزمي | د / هـ | كلية التمريض، كلية الصيدلة، كلية العلوم |
| مبنى الشهيد معاذ الكساسبة | ق | كلية الاقتصاد والعلوم الإدارية، كلية الدراسات العليا |
| مبنى كلية الهندسة | ل | كلية الهندسة التكنولوجية، كلية الفنون والتصميم |
| كلية الصحافة والإعلام | ص | كلية الصحافة والإعلام، كلية الحقوق |
| كلية العلوم المساندة | ت | كلية العلوم المساندة |
| كلية طب الأسنان | ط | كلية طب الأسنان |

The existing كلية الزرقاء التقنية المتوسطة (ز) remains available separately. The legacy IT demo destination is excluded. The supplied academic grouping is authoritative for student presentation; stored Admin content is preserved.

## Directory and Navigator behavior

Directory cards contain a local image, Arabic name, building codes, faculty list and one “Navigate on Campus” action. RTL text, responsive grids, image aspect ratios, lazy loading, hover states and reduced-motion behavior are included. Search retains Arabic/English faculty aliases and building codes.

Directory links use `/Campus/Map?buildingId=<database ID>`. Navigator passes that ID to the destination endpoint, resolves old wing IDs to the canonical building, selects the corresponding dropdown option and focuses the marker. Markers and dropdown options share the same grouped data. There is no extra per-faculty option or manual destination search.

Room number is optional. Western, Arabic-Indic and Persian digits are accepted; 0–99 is Ground Floor, 100–199 First Floor, 200–299 Second Floor and so on through the supported 0–9999 range. Invalid negative, fractional, exponent or nonnumeric input blocks Start Navigation with validation. Guidance explicitly describes the numbering convention and states that navigation ends at the building. It never creates or verifies a classroom. The obsolete database-backed Room Finder service was removed. Room/floor tables remain because Admin, indoor plans and existing detail routes still depend on them.

Use My Location is requested only after a click. Denial leaves manual map selection available; stale geolocation responses cannot overwrite a newer manual start. Start Navigation invokes the existing saved-path routing engine. Route geometry, location markers, progress, remaining distance, ETA, recalculation, arrival, disconnected-network errors and Admin path editing are retained. No entrance or walking connector coordinates were invented.

External directions/location buttons, the URL-generation service, the external-actions JavaScript and its Razor partial were removed. Application navigation remains inside UniSphere. Map-provider attribution is retained.

## Google Maps configuration and limitation

The new optional Google Maps layer uses the Maps JavaScript API and the locally vendored GoogleMutant 0.15.0 Leaflet adapter, retaining the existing Leaflet routing overlays. When configured, Google Map and Google Satellite appear in the embedded map; the original satellite layer remains a fallback. Authentication failure restores the fallback.

The inspected environment has **no `GoogleMaps:ApiKey` configured**. Consequently, live Google tiles could not be verified, and the working embedded satellite map is the current default. Supply a Maps JavaScript API browser key through User Secrets, deployment configuration or `GoogleMaps__ApiKey`; apply HTTP-referrer and API restrictions in Google Cloud. No key was created, printed, stored in source or added to source-controlled JavaScript. Browser API keys necessarily reach the browser through the generated SDK URL.

## Home, shared navigation and images

Home now has a photographic campus hero, “UniSphere / Your Campus. Smarter.” branding, Explore Campus and Campus Navigator actions, blue Campus Navigation and warm Lost & Found service cards, an entrance-photo university identity section and lavender Campus Quick Access. Transportation appears only when its existing feature flag is enabled. No unavailable Events or Services module, fabricated statistic or official logo was added.

The shared navbar has a two-item Campus dropdown and active states; authentication, Admin visibility and POST/antiforgery logout remain intact. The footer links to Directory, Navigator and Lost & Found. Home's existing authentication redirect remains unchanged. The old Room Finder Home CTA and room-search concepts are gone. Obsolete Home selectors were removed from `site.css`; new styles live in `home.css` and `campus-experience.css`.

The two attached text requests were available; the referenced visual screenshot was not attached. The redesign therefore follows the written visual direction, with desktop/mobile screenshot inspection after implementation.

All photographs are stored locally. See [image provenance and unverified building photos](../UniSphere/wwwroot/images/campus/SOURCES.md) for official source URLs and exact usage. Farouq has its verified photograph; other cards use the clearly labelled university courtyard photo. Home uses the courtyard and university entrance photos.

## Validation

| Check | Result |
| --- | --- |
| `dotnet clean UniSphere/UniSphere.csproj` and `dotnet build UniSphere/UniSphere.csproj` | Passed; zero errors and zero warnings |
| Campus suite with disposable migrated LocalDB (`--isolated-localdb`) | 212 passed, including registration/login/logout, Admin, seeding, coordinate preservation and room/floor dependencies |
| Physical-destination regression (`--google-maps-read-only`, historical command name) | Passed; grouping, canonical coordinates, internal ID links and IT exclusion |
| Compiled Razor rendering (`--ui-render`) | 92 passed across student/Admin/driver layouts and core views |
| Routing/network/HTTP suite with disposable LocalDB | 93 passed, including both grouped buildings, legacy B ID resolution, Directory links, optional room rendering and legacy route redirects |
| Isolated Leaflet/browser navigation suite | 69 passed, including 205 → Second Floor, empty room, Arabic digits, permission denial, manual starts, GPS progress and path editing |
| Responsive Chrome review using compiled Razor output | 55 passed at 390, 768, 1024 and 1440 pixels; Home, Directory, selected Navigator, Login and Register |
| Lost & Found suite with disposable LocalDB | 290 passed |
| JavaScript syntax / Git whitespace checks | Passed |

The supplied ten Campus flows are covered by the HTTP, grouping, browser and visual suites. Live geolocation/GPS and route responses are simulated in isolated browser tests; real Google tiles require the missing API key. SQL fixtures are isolated or rolled back; the shared Azure inspection was read-only. The full production app was not started against Azure, avoiding startup seed writes.

## File inventory

Created:

- `UniSphere/Services/NavigatorRoomNumber.cs`
- `UniSphere/Views/Campus/_NavigatorAction.cshtml`
- `UniSphere/wwwroot/css/home.css`
- `UniSphere/wwwroot/css/campus-experience.css`
- `UniSphere/wwwroot/js/campus-google-loader.js`
- `UniSphere/wwwroot/lib/googlemutant/Leaflet.GoogleMutant.js` (original license notice retained)
- Three campus JPGs and `UniSphere/wwwroot/images/campus/SOURCES.md`
- `tests/UniSphere.CampusChecks/redesign-visual-checks.cjs`
- This report

Modified application files:

- `Controllers/CampusController.cs`
- `Data/ZarqaCampusSeeder.cs`
- `Services/CampusDirectory.cs`
- `Views/Home/Index.cshtml`
- `Views/Shared/_Layout.cshtml`, `_CampusNav.cshtml`
- `Views/Campus/Directory.cshtml`, `Map.cshtml`, `Building.cshtml`, `Location.cshtml`, `_Map.cshtml`, `_MapScripts.cshtml`, `_CampusWalkingRoute.cshtml`
- `wwwroot/css/site.css`, `campus-navigation.css`
- `wwwroot/js/campus-finder.js`, `campus-map.js`, `campus-map-layers.js`, `campus-routing.js`

Updated tests: CampusChecks `Program.cs`, `AdvancedCampusChecks.cs`, `GoogleMapsChecks.cs`, `RealCampusChecks.cs`, `UiRenderChecks.cs`, `VerifiedCoordinateChecks.cs`, `browser-checks.cjs`, `ui-browser-checks.cjs`, `outdoor-browser-checks.cjs`, `campus-distance-browser-checks.cjs`; CampusPathChecks `Program.cs` and `browser-checks.cjs`. Existing checks were adapted to the intentional architecture change rather than deleted to hide failures. CampusChecks now supports a disposable LocalDB mode.

Removed:

- `UniSphere/Services/GoogleMapsLinks.cs`
- `UniSphere/Services/RoomFinderService.cs`
- `UniSphere/Views/Campus/FindRoom.cshtml`
- `UniSphere/Views/Campus/Index.cshtml`
- `UniSphere/Views/Campus/_GoogleMapsActions.cshtml`
- `UniSphere/wwwroot/js/campus-google-maps.js`

No old migration was edited; no new migration was created. No commit, push, merge or branch switch was performed.
