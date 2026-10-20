# Campus implementation report — 12 September 2026

Completed the missing services, views, administration actions, and migration referenced by the existing working tree. Existing Campus models, image storage, room/floor administration, indoor navigation, Identity, and Transportation code were reused. No commit, push, or merge was performed.

## Directory and Room Finder

The idempotent initializer supports seven confirmed buildings, nine Arabic codes, 16 structured faculties/entities, and English search aliases. Existing seed identifiers are retained, including intentional deletion exclusions. Concurrent initializers use a transaction-owned database lock. Existing names, activity settings, coordinates, uploaded images, rooms, and floors are preserved.

| Codes | Building | Faculties/entities |
| --- | --- | --- |
| أ / ب | مبنى الفاروق | الشريعة، الآداب، تكنولوجيا المعلومات، العلوم التربوية |
| د / هـ | مبنى الخوارزمي | التمريض، الصيدلة، العلوم |
| ل | مبنى ل | الهندسة التكنولوجية، الفنون والتصميم |
| ص | مبنى ص | الصحافة والإعلام، الحقوق |
| ق | مبنى الشهيد معاذ الكساسبة | الاقتصاد والعلوم الإدارية، الدراسات العليا |
| ط | مبنى ط | طب الأسنان |
| ت | مبنى ت | العلوم الطبية المساندة، الكلية الزرقاء التقنية |

Arabic names are stored in full as structured building contents. Unconfirmed building names use the supplied code only. Room Finder has separate Building Code and Room Number fields, accepts Arabic digits and normalized codes, and derives the floor by integer division by 100. Registered rooms retain their stored details and assigned floor. Unregistered rooms identify the building and derived floor with an explicit notice, without inserting records.

The map searches and selects buildings, highlights their markers, recenters on Zarqa University, and optionally shows the user's location. It makes no classroom GPS claim. The Admin picker loads existing coordinates, populates both fields on a map click, and supports clearing them. Indoor navigation and outdoor routing interfaces remain in the codebase.

## Administration and product state

Admin-only directory management adds codes, faculties/entities, and aliases. Confirmation pages and anti-forgery-protected POST actions delete buildings, additional codes, faculties/entities, aliases, floors, rooms, nodes, and edges. Dependencies block deletion; uploaded files are retained. Facilities use the existing building-content or room representation.

Home presents Campus Navigation and Lost & Found as matching service cards. Lost & Found is visible on Home, navigation, and the footer, with a lightweight Coming Soon page. No Lost & Found backend was added.

Updated 2026-10-20: the obsolete transportation module and its feature flag have been removed from the application. The new `RemoveTransportationModule` migration dropped its six empty dedicated tables on the configured development database. It also passed populated-fixture preservation tests in an isolated database. Campus Directory, Navigator and walking-path data remain separate and retained. See [the current repair report](REPAIR_REPORT_2026-10-20.md).

## Migration

Created and applied `20260912051931_AddCampusDirectoryStructure` to local `UniSphereDb`. No old migration was edited. The existing database already contained directory tables from `20260911145533_AddCampusDirectoryStructure`, whose source was absent from the working tree. The new migration guards existing schema objects and preserves their data. It also succeeds on a fresh database. The existing model snapshot already matched the structured models; EF reports no pending model changes.

## Validation

- Application and test project builds: success, zero warnings/errors.
- Campus suite: **180 passing checks**, with database fixtures rolled back.
- Razor render audit: **57 passing checks**.
- Browser interactions: **41 passing checks**, including all seven requested room examples, map search, coordinate picking, and existing floor-map behavior.
- Responsive browser audit: **284 passing checks**, covering 390, 768, 1024, and 1440 pixel widths.
- Fresh database: all migrations applied successfully and the then-current **174-check** suite passed. The temporary database was removed afterward.
- Transportation enabled preview: navigation plus six protected route entry points behaved normally. Saved configuration stayed false.
- `git diff --check`: passed.

Admin views were audited using rendered role fixtures; deletion and save behavior were tested through controllers/services and rollback database tests. No existing Admin password was accessed or interactive Admin login performed.

## Remaining configuration

- Use **Admin → Campus → Edit Building → Pick location on map** to verify and save building coordinates. No coordinates were invented.
- A campus reference image is not configured. The reference page states this explicitly; building and floor image uploads remain available.
- Legacy `IT` and `ENG` records were retained. `IT` has stored floor/room data, and the available evidence did not establish that either record could safely be deleted. Review them in Campus administration before deactivating or deleting dependencies.
- Existing Admin accounts remain available. Automatic Admin creation requires locally configured `AdminSeed:Email`, `AdminSeed:Password`, and `AdminSeed:FullName` if a new account is needed.

## Files changed

New files:

- `UniSphere/Services/{ApplicationFeatureOptions,CampusDeletionService,CampusDirectory,OutdoorRoutingService,RoomFinderService}.cs`
- `UniSphere/Data/ZarqaCampusSeeder.cs`
- `UniSphere/Data/Migrations/20260912051931_AddCampusDirectoryStructure.cs` and `.Designer.cs`
- `UniSphere/Areas/Admin/Controllers/{CampusDeleteController,CampusDirectoryController}.cs`
- `UniSphere/Areas/Admin/Views/CampusDelete/Confirm.cshtml`
- `UniSphere/Areas/Admin/Views/CampusDirectory/Index.cshtml`
- `UniSphere/Views/Campus/{Directory,FindRoom,Map,Reference}.cshtml`
- `UniSphere/Views/Home/LostFound.cshtml`
- `UniSphere/Views/Shared/_CampusNav.cshtml`
- `UniSphere/wwwroot/css/campus-navigation.css`
- `UniSphere/wwwroot/js/{building-location-picker,campus-finder}.js`
- `tests/UniSphere.CampusChecks/RealCampusChecks.cs`
- `tests/UniSphere.CampusChecks/outdoor-browser-checks.cjs`
- `docs/CampusImplementationReport.md`

Updated files:

- `UniSphere/Areas/Admin/Controllers/CampusController.cs`
- `UniSphere/Areas/Admin/Views/CampusMap/Index.cshtml`
- `UniSphere/Controllers/HomeController.cs`
- `UniSphere/Views/Campus/Location.cshtml`
- `UniSphere/Views/Home/Index.cshtml`
- `UniSphere/Views/Shared/_Layout.cshtml`
- `tests/UniSphere.CampusChecks/UiRenderChecks.cs`
- `tests/UniSphere.CampusChecks/ui-browser-checks.cjs`
