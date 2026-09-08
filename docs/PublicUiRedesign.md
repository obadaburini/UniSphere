# Public UI redesign

## Delivered

Home has a two-column navy/teal hero, a responsive SVG campus illustration, working search chips, three equal-height service cards, a compact four-item feature strip, and a dark call-to-action banner. Illustration elements do not claim live locations or bus times. Lost & Found stays unavailable.

The compact shared header includes active navigation, Bootstrap transportation and account dropdowns, the existing Driver-only My Trips link, and Admin-only dashboard link. Logout remains an antiforgery-protected POST. The dark footer uses four columns with existing routes, role-aware My Trips, and plain university/project labels.

`Views/Shared/_BackLink.cshtml` is a reusable typed partial receiving a URL and descriptive label. Campus public/admin hierarchy pages and Transportation detail/form pages use explicit parent routes, including Driver Trip Details returning to My Trips. Existing cancel actions are preserved. Breadcrumbs now include Home and identify the current page; Transportation is a section label because there is no separate transportation landing action.

Reusable presentation rules live in `wwwroot/css/site.css`: container width, navy/teal palette, button treatment, headings, cards, map/viewer borders, empty states, breadcrumbs, back links, focus outlines, reduced motion, and responsive header/footer/hero layouts. Existing `ui.css` remains in place. No UI framework or production JavaScript was added.

## Files

Created:

- `UniSphere/Views/Shared/_BackLink.cshtml`
- `tests/UniSphere.CampusChecks/UiRenderChecks.cs`
- `tests/UniSphere.CampusChecks/ui-browser-checks.cjs`
- `docs/PublicUiRedesign.md`

Modified for this request (brace lists enumerate filenames):

- `UniSphere/Views/Home/Index.cshtml`
- `UniSphere/Views/Shared/_Layout.cshtml`
- `UniSphere/wwwroot/css/site.css`
- `UniSphere/Views/Campus/{Index,Building,Floor,Location}.cshtml`
- `UniSphere/Areas/Admin/Views/Campus/{Index,BuildingDetails,BuildingForm,FloorDetails,FloorForm,RoomDetails,RoomForm}.cshtml`
- `UniSphere/Areas/Admin/Views/CampusMap/{Index,PointForm,EdgeForm}.cshtml`
- `UniSphere/Views/Buses/{Index,Create,Edit,Delete,Details}.cshtml`
- `UniSphere/Views/BusRoutes/{Index,Create,Edit,Delete,Details}.cshtml`
- `UniSphere/Views/Stations/{Index,Create,Edit,Delete,Details}.cshtml`
- `UniSphere/Views/Trips/{Index,MyTrips,Create,Edit,Details,Cancel,Start,Complete}.cshtml`
- `UniSphere/Views/Drivers/{Index,Create,Edit,Details}.cshtml`
- `tests/UniSphere.CampusChecks/Program.cs` (optional UI rendering check mode)

Prior uncommitted work is preserved. No business controllers, services, schema, migrations, or authentication configuration were changed for this redesign. A before/after comparison of the existing controller/model/service/Program diffs confirmed those diffs were unchanged. No commit, push, or merge was performed.

## Verification

- Build: zero warnings and zero errors, using an isolated output directory because an already-running UniSphere instance held the normal output executable open.
- 39 Razor checks: actual compiled views with isolated Student/Admin/Driver principals and sample models; checks include role-aware navigation, POST logout/antiforgery, Transportation listings/details, Campus admin form, and Driver back-link destination. No fixture records are inserted into the database. Fixture data-protection keys are ephemeral.
- 196 Chrome checks: widths 390, 768, 1024, 1440; real public Home, Campus, building/floor/room details, Login/Register, mobile menu open/close, equal-height cards, search links, authentication redirects, and rendered role fixtures for Transportation and account dropdowns. No horizontal page overflow detected at these widths. Screenshots of Home, Campus, and Trip Details were visually reviewed.
- `git diff --check` passes.

Run from the solution directory after stopping your existing Run session:

```powershell
dotnet build UniSphere.sln --no-restore
dotnet run --project tests/UniSphere.CampusChecks -- --ui-render
dotnet run --project UniSphere --no-launch-profile --urls http://127.0.0.1:5188
# In another terminal with Node and Chrome installed:
node tests/UniSphere.CampusChecks/ui-browser-checks.cjs
```

The browser check can also use `UNISPHERE_CHECK_URL` and `CHROME_PATH`. Saved role fixtures use the local port 5188 for assets. Run Razor checks first to include those fixtures in the browser checks. They verify presentation, not a complete authenticated controller/database workflow.

## Review locally

Stop the old Run session and restart to load the new compiled Razor pages. No migration or database update is needed. Review the homepage and menu with your real Student/Admin/Driver accounts, follow Campus hierarchy/back links, and try existing Transportation create/edit/cancel flows with your own data. Bootstrap Icons and map assets still require their existing CDN connectivity.

Automatic approval review rejected stopping the pre-existing process because of a usage-limit error. It was left untouched; the separately built preview was used for verification and stopped afterward.
