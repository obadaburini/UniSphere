> Historical audit: the canonical student domain was corrected to `@zu.edu.jo` on 2026-10-11. Earlier domain references below describe the implementation at that time; see `STUDENT_EMAIL_DOMAIN_AUDIT.md`.

# UniSphere ten-task audit

Completed locally on 2026-10-10. Working behavior was inspected before changes. Earlier building-normalization work remains preserved; see `CAMPUS_BUILDING_NORMALIZATION.md` for its data-transfer details.

| Task | Before | Status | What was fixed | Test result |
| --- | --- | --- | --- | --- |
| 1: Dashboard route editing | FAIL | FIXED | Manage Routes opens the existing map editor directly with `manageRoutes=true`; existing role and antiforgery protection retained. | PASS: rendered dashboard link and browser auto-open of editor; path HTTP authorization checks. |
| 2: Login navbar and CTA | PASS | PASS | Preserved shared public layout/navbar and Create Account below Sign In. | PASS: bilingual Razor rendering and responsive browser checks. |
| 3: Password visibility | FAIL | FIXED | Accessible localized buttons on login and both registration password inputs; initially hidden, keyboard usable, values retained. | PASS: client toggles and native keyboard activation in desktop/mobile browser matrix. |
| 4: Student ID registration | PARTIAL | FIXED | Numeric ID validated on server; fixed suffix generates `<ID>@edu.zu.jo`; rejects duplicate new and legacy accounts. Existing legacy email login and Lost & Found ID extraction retained. | PASS: invalid input, real Identity creation/Student role, duplicates, and new/legacy login in rollback fixtures. |
| 5: Auth platform messaging | PARTIAL | FIXED | Shared One Smart Platform panel presents Campus and Lost & Found, including mobile, both languages and directions. | PASS: bilingual rendering and responsive browser matrix. |
| 6: Routed voice guidance | PARTIAL | FIXED | Server exposes selected edge distances and maneuver steps; visual and spoken guidance use the same route contract. | PASS: weighted route/steps, 50 voice checks, browser language/voice lifecycle checks. Physical GPS and installed voice audio remain device checks. |
| 7: Home hero | FAIL | FIXED | Removed the two short anchor-scroll actions; retained useful feature cards. | PASS: rendered hero assertions. |
| 8: Time-based theme default | FAIL | FIXED | Local 06:00–18:00 light default, otherwise dark; saved/manual preference wins, including unavailable storage. Early initialization avoids initial theme mismatch. | PASS: 10 AM/10 PM, exact boundaries, saved preferences and storage-disabled checks. |
| 9: Admin Lost & Found | FAIL | FIXED | Server-side all/cards/items and newest/oldest filters combine with search; GET state retained, compact localized controls. Existing admin access preserved. | PASS: all six combinations with SQL search fixtures and rendered selected values. |
| 10: Building normalization | PARTIAL | FIXED | Preserved canonical records, image/coordinates and transferred relationships; direct route API now resolves archived building IDs to canonical destinations. | PASS: normalization, idempotence, legacy route API, single cards/destinations, codes/faculties and custom image preservation. |

## Navigation sources and limits

The existing embedded walking router is the saved campus graph, using Dijkstra; Google Maps supplies map tiles/external links, not a Directions/Routes step response. No external provider steps were available to consume. The existing router and editor were retained.

- **Distance:** sum of the selected graph edge weights. The API returns `SegmentDistancesMeters`; client progress and speech use their cumulative offsets rather than remeasuring raw coordinates.
- **Duration:** explicitly estimated from routed distance at 1.4 metres/second (`DurationSeconds`), not a Google travel-time prediction.
- **Steps:** `CampusRouteGuidance` derives headings and maneuvers from selected graph nodes, combining straight segments until a bearing change of at least 30 degrees; step distances come from edge weights. U-turn threshold is 160 degrees. These are graph-derived steps, not Google instructions.
- **Speech:** localized formatting of those server steps, total route summary and progress along the displayed route; existing mute, repeat suppression, arrival/off-route and selected-language handling retained.

No destination side or doorway connector was invented. Navigation terminates at the saved route/entrance. Real-device GPS accuracy and actual installed English/Arabic speech output were not physically tested; automated speech tests use mocked browser speech APIs.

## Validation

`dotnet clean UniSphere/UniSphere.csproj` succeeded. Final `dotnet build UniSphere/UniSphere.csproj` succeeded with **0 warnings and 0 errors**.

Passing checks:

- CampusChecks `--platform-audit`: 20 checks.
- CampusChecks `--registration-audit`: real Identity and legacy compatibility plus all six SQL filter/sort combinations with search. Fixture writes rolled back.
- CampusChecks `--ui-render`: 232 Razor checks, including existing transport, culture, theme and antiforgery coverage.
- `platform-client-checks.cjs`: 21 checks.
- `platform-browser-checks.cjs`: 96 checks across English/Arabic, light/dark, 1440/390 widths.
- `voice-checks.cjs`: 50 checks.
- `voice-browser-checks.cjs`: desktop/mobile language, missing/late voice selection and lifecycle checks.
- CampusPathChecks: 125 graph, routing and HTTP checks.
- CampusPathChecks `browser-checks.cjs`: 85 checks, including direct editor opening.
- CampusChecks `--building-normalization`: canonical metadata, relationships, code resolution, idempotence and archived-ID routing checks, with rollback fixtures.

**Separate existing failure:** the general CampusChecks run still fails decoding its existing PNG upload fixture in `AdvancedCampusChecks.cs` (CampusImageException). This failure also occurred before this audit. The test was not removed or disabled. The full Lost & Found suite creates/drops a disposable database, so it was not run under the user's no-database-drop instruction; relevant SQL filters, Identity and rendered views were checked independently with rollback transactions.

## Files created in this audit

- `UniSphere/Services/CampusRouteGuidance.cs`
- `UniSphere/wwwroot/js/account-password.js`
- `tests/UniSphere.CampusChecks/PlatformAuditChecks.cs`
- `tests/UniSphere.CampusChecks/RegistrationAuditChecks.cs`
- `tests/UniSphere.CampusChecks/platform-client-checks.cjs`
- `tests/UniSphere.CampusChecks/platform-browser-checks.cjs`
- `docs/PLATFORM_TEN_TASK_AUDIT.md`

## Files modified in this audit

- `UniSphere/Areas/Admin/Controllers/LostAndFoundController.cs`
- `UniSphere/Areas/Admin/Views/Dashboard/Index.cshtml`
- `UniSphere/Areas/Admin/Views/LostAndFound/Index.cshtml`
- `UniSphere/Controllers/AccountController.cs`
- `UniSphere/Resources/SharedResource.resx`
- `UniSphere/Resources/SharedResource.ar.resx`
- `UniSphere/Services/CampusRoutingService.cs`
- `UniSphere/Services/StudentEmail.cs`
- `UniSphere/ViewModels/Account/RegisterViewModel.cs`
- `UniSphere/ViewModels/Campus/CampusRouteModels.cs`
- `UniSphere/Views/Account/Login.cshtml`
- `UniSphere/Views/Account/Register.cshtml`
- `UniSphere/Views/Account/_AccountIntro.cshtml`
- `UniSphere/Views/Campus/_CampusWalkingRoute.cshtml`
- `UniSphere/Views/Campus/_VoiceTranslations.cshtml`
- `UniSphere/Views/Campus/_WalkingPathEditor.cshtml`
- `UniSphere/Views/Home/Index.cshtml`
- `UniSphere/wwwroot/css/ui.css`
- `UniSphere/wwwroot/js/campus-paths.js`
- `UniSphere/wwwroot/js/campus-routing.js`
- `UniSphere/wwwroot/js/campus-voice.js`
- `UniSphere/wwwroot/js/preferences.js`
- `UniSphere/wwwroot/js/theme-init.js`
- `tests/UniSphere.CampusChecks/Program.cs`
- `tests/UniSphere.CampusChecks/UiRenderChecks.cs`
- `tests/UniSphere.CampusChecks/voice-checks.cjs`
- `tests/UniSphere.CampusChecks/BuildingNormalizationChecks.cs` (created during earlier normalization, enhanced in this audit)
- `tests/UniSphere.CampusPathChecks/browser-checks.cjs`

Additional pre-existing dirty normalization files were preserved: Admin Campus/CampusDirectory/Dashboard controllers, Admin Campus view, public Campus controller, ZarqaCampusSeeder, CampusDeletionService, CampusDirectory, Campus Directory view, GoogleMapsChecks and RealCampusChecks. Earlier new files `CampusBuildingNormalizer.cs` and `docs/CAMPUS_BUILDING_NORMALIZATION.md` were retained.

**Removed files:** none. **Migrations:** none; old migrations unchanged. No database was dropped, no verified record deleted, and no commit, push, merge or branch switch was performed in this audit. No permanent database fixture changes were made during this audit; earlier explicitly requested normalization is documented separately.
