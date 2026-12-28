# Campus continuation review — 27 September 2026

Continued the existing uncommitted implementation. No commit, push, application restart, shared-database migration, or shared walking-network write was performed. Existing Lost & Found work was preserved.

## Completed behavior

- Removed database-backed indoor navigation: `Floor`, `Room`, `RoomType`, indoor `NavigationNode`, `NavigationEdge`, `NodeType`, their DbSets, constraints, relationships, form/detail/plan models, controller actions, services and views. Building images remain supported; the unused floor-image upload branch was removed without deleting stored images.
- Kept `Building`, `BuildingCode`, `BuildingContent`, `BuildingAlias`, intentional seed exclusions, `CampusNode`, `CampusEdge`, `CampusPathService`, `CampusRoutingService`, Dijkstra and the Admin walking-path editor. The outdoor service/controller/editor sources were unchanged.
- Room input is optional and independent of any database room record. Client and server reject negative numbers, decimals, letters, more than three digits and numbers >=500. Arabic and Persian decimal digits normalize to ASCII. The guidance endpoint and map/route query validate the input; invalid queries return HTTP 400.
- Floor inference: 0–99 Ground / الأرضي; 100–199 First / الأول; 200–299 Second / الثاني; 300–399 Third / الثالث; 400–499 Fourth / الرابع. It is numbering guidance, not a claim that a classroom exists.
- Removed Start Navigation. A selected destination and either GPS or manual origin trigger routing in either order. Destination changes and significant origin changes recalculate. Requests debounce for 100 ms; changes below 5 m are ignored unless forced. Aborts and generation checks prevent stale responses from replacing newer routes.
- Kept nearest active node routing, the configured starting-distance limit, graph-only geometry, remaining distance/ETA, GPS progress, accuracy gating, arrival detection and watcher cleanup. An off-route episode warns once and schedules automatic recalculation with a 15-second cooldown. Disconnected routes still report failure; no direct-line fallback is introduced.
- Fullscreen uses a fixed, viewport-filling workspace so mobile browsers do not need a privileged Fullscreen API call. The same Leaflet instance, route, markers, metrics and voice control remain. Exit button and Escape restore layout and focus. Keyboard focus stays inside the workspace while expanded. `invalidateSize()` runs on transitions and resize; page restoration resumes observation.
- On mobile, the existing native destination select opens as a compact list of up to five visible options with bounded height/internal scrolling. Touch sizing and selected value remain. Desktop remains a normal select. No search widget was added.
- Voice is opt-in, with a persisted On/Off preference. SpeechSynthesis uses the current site language and a matching installed voice where available. Instructions derive from route geometry/progress: starting distance, meaningful left/right turns, off-route recalculation and arrival. Turn IDs, event state and throttling suppress repeated GPS announcements; arrival speaks once. Muting cancels queued speech. Hidden pages stay silent. Visual directions remain available if speech is unsupported.

## Migration and safe preparation

Migration: `20260926175034_RemoveIndoorRoomsAndFloors`.

`Up` consists of exactly four `DropTable` operations, in this order:

1. `NavigationEdges` — obsolete indoor edges, including their indexes/constraints.
2. `NavigationNodes` — obsolete indoor points and room/floor foreign keys.
3. `Rooms` — records, indexes, alternate key and floor foreign key.
4. `Floors` — records, indexes and building foreign key.

It does **not** alter/drop Buildings, codes, faculties/contents, aliases, seed exclusions, outdoor CampusNodes/CampusEdges, Identity, Lost & Found, or transportation tables. The model snapshot and migration designer reflect only the indoor removal. No new graph schema or destination table is added. EF's `has-pending-model-changes` reports no model changes since the migration.

`Down` recreates the four schemas and constraints; it cannot recover deleted rows. Back up any indoor data that must be retained before an operator applies the migration. An idempotent SQL script is prepared at `artifacts/RemoveIndoorRoomsAndFloors.sql`. It was generated, reviewed and not applied to the shared database.

The migration check creates a unique disposable LocalDB database, migrates to `AddCampusWalkingPaths`, inserts an indoor hierarchy and outdoor graph, upgrades, verifies all other tables and the preserved graph/building/faculty/alias values, then tests Down/Up. All eight migration checks passed. Only disposable databases were removed.

New destination records use the existing startup seeder. Their seed definitions are ready in code; they have **not** been inserted into the shared database during this task. The normal seeder will add them on a subsequent application startup. Existing IDs, coordinates, edited names and intentional deletions are preserved.

## Plus Code resolution and confidence

Decoded using [Google's official Open Location Code implementation](https://github.com/google/open-location-code), downloaded from its [JavaScript source](https://raw.githubusercontent.com/google/open-location-code/main/js/src/openlocationcode.js). The audited decoder SHA-256 is `271165812e3007d71b025b518cb2c0424a2646cb94cb5751521f3313d4b1e505`.

Short codes were recovered relative to Zarqa University's published coordinate, 32.059026, 36.155899 ([university geographic reference](https://www.wikidata.org/wiki/Q8066876)), and cross-checked against a Zarqa city reference in the same local code area. Each accepted code recovered the prefix `8G4R`. All fifteen accepted centers fall within 500 m of the campus reference and are geographically consistent with nearby existing verified campus coordinates. `tests/UniSphere.CampusChecks/resolve-plus-codes.cjs` reproduces the audit against the official decoder and compares every seed coordinate, including the rejected outlier.

These are **resolved code-cell centers**, not surveyed entrances. Geographic decoding and campus plausibility were checked. The supplied association between each name and its precise code was not independently established for every place. No coordinates were invented or shifted to fit the graph. Shared codes intentionally retain separate logical destination records.

| Supplied destination | English UI label | Category | Full Plus Code | Latitude | Longitude |
|---|---|---|---|---:|---:|
| البنك العربي الاسلامي | Islamic International Arab Bank | Banking | 8G4R3553+W9 | 32.0598125 | 36.1534375 |
| مدرج القدس | Al-Quds Hall | Auditorium | 8G4R3564+2HP | 32.0600875 | 36.156453125 |
| كافتيريا المركزية | Central Cafeteria | Food | 8G4R3563+3VH | 32.0601875 | 36.154734375 |
| القبول والتسجيل والمالية | Admissions, Registration and Finance | Administration | 8G4R3563+3VH | 32.0601875 | 36.154734375 |
| كافتيريا الاقتصاد | Economics Cafeteria | Food | 8G4R3554+39W | 32.0577375 | 36.155953125 |
| مدرج زاركي | Zarki Plidium Theater | Auditorium | 8G4R3565+43X | 32.0603625 | 36.157734375 |
| الصاله الرياضيه | Sports Hall | Sports | 8G4R3554+38M | 32.0577125 | 36.155796875 |
| المركز الصحي | Health Center | Health | 8G4R3563+3VH | 32.0601875 | 36.154734375 |
| رئاسة الجامعة | University Presidency | Administration | 8G4R3564+76Q | 32.0607125 | 36.155609375 |
| مكتبة الجامعة | University Library | Library | 8G4R3564+C43 | 32.0610125 | 36.155296875 |
| BookShop (متجر الكتب) | BookShop | Services | 8G4R3554+XFC | 32.0599375 | 36.156140625 |
| مصلى الإناث | Women's Prayer Room | Religious | 8G4R3554+WHQ | 32.0598375 | 36.156484375 |
| مصلى الذكور | Men's Prayer Room | Religious | 8G4R3554+WHQ | 32.0598375 | 36.156484375 |
| السكوير | The Square | Campus Landmark | 8G4R3553+JXM | 32.0590875 | 36.154921875 |
| مسجد جامعة الزرقاء | Zarqa University Mosque | Religious | 8G4R3552+GV9 | 32.0587875 | 36.152234375 |

**Excluded:** كتلة العهد جامعة الزرقاء الخاصة, `3379+233` → `8G4R3379+233` → **32.0625125, 36.067671875**. The code resolves, but its center is approximately 8.3 km west of the campus. It was not inserted as a campus destination. Its intended campus location and official English name remain unresolved; a corrected location reference is needed.

Name checks used these primary sources:

- The [bank's locator](https://iiabank.com.jo/en/branches-atm-locator/branchmap?lat=32.0067949&lng=35.8720739&page=17) names a Zarqa Private University branch ATM and supplies the bank's English institutional name. This does not independently verify the supplied code's exact bank entrance.
- The [university event listing](https://www.zu.edu.jo/en/EventsForm/EventsDetails.aspx?id=86) uses “Al-Quds Hall”; this existing official wording is used in English.
- The [university graduation news](https://www.zu.edu.jo/EN/NewsForm/NewsDetails.aspx?id=2493) uses “Zarki Plidium Theater”; that wording is reused instead of inventing a new spelling.
- The [university health-center announcement](https://www.zu.edu.jo/EN/AnnouncesForm/AnnouncesDetails.aspx?id=573) and [medical services page](https://www.zu.edu.jo/en/portals/Students/MedicalServices.aspx?page=4) support the Health Center name and service.

No authoritative official English names were established for the two cafeterias, combined admissions/registration/finance destination, sports hall, presidency, library, two prayer rooms, square or mosque. Their English UI strings are descriptive translations of the supplied Arabic names, **not claims of official naming**. BookShop is the user's supplied English spelling; متجر الكتب is its Arabic UI translation. All new records keep `OfficialNameConfirmed = false` pending site-level confirmation. Arabic and English labels use the existing SharedResource pattern, with English search aliases and unchanged `building-{id}` route identities.

## Validation

- Main project and Campus/CampusPath/LostAndFound test builds: **0 errors, 0 warnings**, using `CampusRefinement` configuration with `UseAppHost=false` to avoid the running app's locked outputs.
- Campus domain/database suite: **264 checks passed**, plus **8 migration checks**. Includes seed preservation/idempotence, all fifteen places, finite campus-area coordinates, distinct shared-code destinations, bilingual names, room boundaries and existing Identity behavior.
- Outdoor path/network/HTTP suite: **125 checks passed**. Includes snapping, intersections, edge splitting, components, Dijkstra, authorization/antiforgery, start-distance behavior and valid/invalid room HTTP queries.
- Isolated routing/editor browser suite: **73 checks passed**. Includes manual/GPS auto-routing in either order, changing destination, duplicates, aborted/stale responses, blue/gray progress, ETA, arrival, off-route automatic recalculation, map editing, save/delete and validation.
- Razor UI suite: **156 checks passed**, including Arabic/English rendering and updated Admin fixtures.
- Responsive/fullscreen Chrome suite: **836 checks passed** across widths 390, 768, 1024 and 1440, both languages and themes. Enter/Exit/Escape, same route/user marker, reachable control, Leaflet invalidation, full destination-list scrolling and selected-value preservation were exercised. Mobile Arabic fullscreen screenshot was visually inspected.
- Deterministic voice suite: **30 checks passed**, covering both languages, turn geometry, mute/unmute, repeated fixes, off-route events, quiet recalculation, arrival once and background silence. This mocks the speech engine; it does not prove device audio playback.
- Official Plus Code decoder audit: **15 accepted mappings and 1 excluded outlier reproduced**.
- Lost & Found disposable-database regression suite: **328 checks passed**.
- Camera/Admin responsive browser regression suite: **444 checks passed**, including the updated Campus dashboard and directory fixtures. No camera source changes were needed.
- `git diff --check` passed.

Test logs and the SQL script are in `artifacts/`. Browser screenshots are in the temporary output directory printed by the corresponding test runner. The tests use isolated hosts/mock browser APIs/disposable databases; no production graph connectivity or real-phone GPS accuracy is claimed.

Reproduction examples (from repository root):

```powershell
dotnet build tests/UniSphere.CampusChecks --no-restore -c CampusRefinement -p:UseAppHost=false
dotnet tests/UniSphere.CampusChecks/bin/CampusRefinement/net8.0/UniSphere.CampusChecks.dll --isolated-localdb
dotnet tests/UniSphere.CampusChecks/bin/CampusRefinement/net8.0/UniSphere.CampusChecks.dll --ui-render
dotnet build tests/UniSphere.CampusPathChecks --no-restore -c CampusRefinement -p:UseAppHost=false
dotnet tests/UniSphere.CampusPathChecks/bin/CampusRefinement/net8.0/UniSphere.CampusPathChecks.dll --isolated-localdb
node tests/UniSphere.CampusPathChecks/browser-checks.cjs
node tests/UniSphere.CampusChecks/redesign-visual-checks.cjs
node tests/UniSphere.CampusChecks/voice-checks.cjs
node tests/UniSphere.CampusChecks/resolve-plus-codes.cjs
```

## Device checks still needed

Real Android/iOS tests should confirm installed Arabic/English speech voices, browser audio activation, GPS accuracy and permission behavior over HTTPS, walking turns and off-route re-entry, safe areas/browser bars/rotation and native touch selection. Each destination can route through a connected nearby test graph; the actual saved campus network was not modified or claimed connected to every new location. Code centers must be reviewed on site before treating them as entrances. Fullscreen fills the browser viewport; it does not promise to hide the mobile browser's own chrome.

## Files added or changed for this Campus work

Paths below are relative to the repository root. Earlier unrelated uncommitted Lost & Found files remain outside this inventory.

- `UniSphere/Data/CampusPlaceSeeds.cs` (new); `ZarqaCampusSeeder.cs`, `ApplicationDbContext.cs`, `CampusModelConfiguration.cs`.
- `UniSphere/Data/Migrations/20260926175034_RemoveIndoorRoomsAndFloors.cs`, its `.Designer.cs` (new), and `ApplicationDbContextModelSnapshot.cs`.
- `UniSphere/Models/Campus/CampusEntities.cs`; `UniSphere/ViewModels/Campus/CampusViewModels.cs`; `UniSphere/ViewModels/Admin/AdminDashboardViewModel.cs`.
- `UniSphere/Controllers/CampusController.cs`, `CampusRoutingController.cs`; `UniSphere/Areas/Admin/Controllers/CampusController.cs`, `DashboardController.cs`; `UniSphere/Program.cs`.
- `UniSphere/Services/CampusDirectory.cs`, `CampusDeletionService.cs`, `CampusImageStorage.cs`, `NavigatorRoomNumber.cs`.
- `UniSphere/Views/Campus/Map.cshtml`, `Building.cshtml`, `_Map.cshtml`; `UniSphere/Areas/Admin/Views/Campus/Index.cshtml`, `BuildingDetails.cshtml`, `BuildingForm.cshtml`; `UniSphere/Areas/Admin/Views/Dashboard/Index.cshtml`.
- `UniSphere/Resources/SharedResource.resx`, `SharedResource.ar.resx`.
- `UniSphere/wwwroot/js/campus-finder.js`, `campus-routing.js`, `campus-map.js`; new `campus-navigation-ui.js`, `campus-voice.js`.
- `UniSphere/wwwroot/css/navigator.css` (continued from untracked work), `theme.css`, `ui.css`, `site.css`.
- `tests/UniSphere.CampusChecks/Program.cs`, `AdvancedCampusChecks.cs`, `RealCampusChecks.cs`, `CampusUpdateChecks.cs`, `UiRenderChecks.cs`, `browser-checks.cjs`, `campus-distance-browser-checks.cjs`, `redesign-visual-checks.cjs`; new `CampusMigrationChecks.cs`, `CampusPlaceChecks.cs`, `voice-checks.cjs`, `resolve-plus-codes.cjs`.
- `tests/UniSphere.CampusPathChecks/Program.cs`, `browser-checks.cjs`.
- `tests/UniSphere.LostAndFoundChecks/camera-browser-checks.cjs`: replaced the removed indoor-map fixture with active Campus directory management and updated dashboard expectations to three remaining counts. Camera implementation unchanged.
- `docs/CampusRefinementReview.md` (this report).

## Files deleted

```text
UniSphere/Areas/Admin/Controllers/CampusMapController.cs
UniSphere/Areas/Admin/Views/Campus/FloorDetails.cshtml
UniSphere/Areas/Admin/Views/Campus/FloorForm.cshtml
UniSphere/Areas/Admin/Views/Campus/RoomDetails.cshtml
UniSphere/Areas/Admin/Views/Campus/RoomForm.cshtml
UniSphere/Areas/Admin/Views/CampusMap/EdgeForm.cshtml
UniSphere/Areas/Admin/Views/CampusMap/Index.cshtml
UniSphere/Areas/Admin/Views/CampusMap/PointForm.cshtml
UniSphere/Areas/Admin/Views/CampusMap/_ViewImports.cshtml
UniSphere/Services/CampusNavigationService.cs
UniSphere/Services/CampusPlanService.cs
UniSphere/Views/Campus/Floor.cshtml
UniSphere/Views/Campus/Location.cshtml
UniSphere/Views/Campus/_FloorPlan.cshtml
UniSphere/Views/Campus/_RoutePreview.cshtml
UniSphere/wwwroot/js/campus-point-selector.js
UniSphere/wwwroot/js/floor-plan.js
```

Historical migrations remain intact so existing installations can migrate forward. Obsolete indoor-only browser assertions were removed; outdoor routing and Admin graph coverage remain and were rerun.
