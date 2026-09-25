# Campus navigation UI/UX update

## Scope and pages

Redesigned Campus Map, Campus Directory, Building, Find Room, Room Location, and the Campus rooms/facilities index. No non-Campus product pages were redesigned. Existing workspace changes were preserved; no commits or pushes were made.

Both roles use the Esri Satellite layer in Leaflet. The OpenStreetMap layer and Map/Satellite selector were removed. The server-rendered Admin role flag continues to determine walking-network visibility, and the existing server authorization and antiforgery controls remain intact.

Students have a large map with a 320px navigation sidebar on desktop. At 900px and below, the panel sits below the map, without covering the route; location buttons have 44px touch targets. Destination details and secondary actions are collapsible. Recenter remains on the map. Search, destination selection, location controls, route metrics, and Clear Route are grouped in the panel.

Admins additionally have grouped Walking Paths, Path Editing, and Network Validation controls. Endpoint information and editing actions appear during editing; deletion appears only for a selected segment. Validation retains component and isolated-node visualization. Manual location and GPS actions are disabled during path editing, and pending GPS acquisition callbacks are invalidated.

## Actions and navigation

- Removed the ordinary Calculate Route action from the visible flow. Recalculate Route appears for routing failures, off-route status, or GPS retry conditions.
- Removed duplicate View on Map links where Navigate on Campus already provides that destination.
- Made Navigate on Campus the primary destination action across Directory, Building, Find Room, and Location.
- Demoted both Google Maps links to small secondary text actions; their URLs, new-tab behavior, and security attributes are preserved.
- Moved destination details, Clear Selection, and Clear My Location into expandable options. Removed the duplicate floating distance display from the navigation map.
- Set Location Manually enables one-click placement through the shared CampusLocation state. Cancel leaves the previous origin intact. Manual origins remain manual until Use My Location is chosen and do not start a GPS watcher.
- GPS success, manual placement, destination selection, and destination changes automatically schedule routing when both inputs exist, including after a route has been cleared.
- Requests are debounced by 100ms and keyed by destination, coordinates, and manual/GPS mode. Identical pending or completed automatic requests are suppressed. Superseded requests are aborted immediately; generation checks prevent late responses from restoring old routes. Clear also invalidates pending requests.
- All origin coordinates continue through the existing nearest-active-node and maximum-start-distance rules. No straight-line fallback, student graph mutations, or database location storage was introduced.

## Progress and estimates

The existing ordered server route is rendered using gray traveled (`#6b7280`) and bright-blue remaining (`#008cff`) polylines. GPS projects onto the nearest route segment; cumulative segment lengths locate the split. Progress only advances, in increments of at least 2 meters to reduce jitter updates. Arrival completes the entire route. Identical metric/status text is not repeatedly replaced.

Remaining distance is the sum of route geometry segment lengths minus confirmed progress, using Leaflet geographic distances. Under 1km it is displayed in meters; longer routes use one decimal kilometer. ETA divides remaining distance by the single walking-speed setting `data-walking-speed="1.4"` in `_CampusWalkingRoute.cshtml`. Under one minute displays `< 1 min`; otherwise minutes are rounded. Arrival displays `0 m` and `Arrived`.

Preserved thresholds in `campus-routing.js`:

- Off-route: more than 30m from the route; progress freezes and recalculation becomes available.
- Poor GPS: reported accuracy worse than 40m pauses progress.
- Arrival: within 15m of the endpoint and within 15m along the route from its end.

The route fits once at calculation. GPS updates move the existing marker without changing the camera. Watches stop on clear, arrival, editing, page exit, and map unload. Returning from the browser back/forward cache resumes eligible GPS navigation.

## Files changed by this UI/UX request

Application views, under `UniSphere/Views/Campus/`:

- `Map.cshtml`
- `Index.cshtml`
- `Directory.cshtml`
- `Building.cshtml`
- `FindRoom.cshtml`
- `Location.cshtml`
- `_CampusWalkingRoute.cshtml`
- `_GoogleMapsActions.cshtml`
- `_WalkingPathEditor.cshtml`

Scripts, under `UniSphere/wwwroot/js/`:

- `campus-map-layers.js`
- `campus-routing.js`
- `campus-location.js`
- `campus-finder.js`
- `campus-google-maps.js`
- `campus-paths.js`

Styles: `UniSphere/wwwroot/css/campus-navigation.css`.

Tests:

- `tests/UniSphere.CampusChecks/GoogleMapsChecks.cs` (repairs the already-referenced missing test class)
- `tests/UniSphere.CampusChecks/UiRenderChecks.cs`
- `tests/UniSphere.CampusChecks/campus-distance-browser-checks.cjs`
- `tests/UniSphere.CampusChecks/outdoor-browser-checks.cjs`
- `tests/UniSphere.CampusChecks/ui-browser-checks.cjs`
- `tests/UniSphere.CampusPathChecks/Program.cs`
- `tests/UniSphere.CampusPathChecks/browser-checks.cjs`

Report: `docs/CampusNavigationUIUX.md`.

No application controller, service, schema, migration, authorization, or coordinate changes were made by this UI/UX request. Earlier uncommitted changes to those files remain as they were.

## Verification

- `dotnet build .\UniSphere\UniSphere.csproj`: passed, zero warnings and zero errors (NuGet restore required network permission).
- Campus server checks: 77 passed.
- CampusPath server checks with `--isolated-localdb`: 85 passed, including Dijkstra, intersections, nearest-node thresholds, antiforgery, and Student mutation denial.
- Razor view/role rendering checks: 105 passed.
- Google Maps coordinate/link checks: passed.
- CampusPath browser checks: 60 passed, including auto-routing in either input order, manual-origin changes, duplicate suppression, stale-response rejection, progress, ETA, arrival, watcher cleanup, and Admin editing/cancel/delete/validation.
- Existing Campus browser suite with `UNISPHERE_CAMPUS_ONLY=1`: 51 passed.
- Existing responsive browser suite with `UNISPHERE_CAMPUS_ONLY=1`: 115 passed at 390, 768, 1024, and 1440px, including rendered Student/Admin Campus pages. Student mobile and Admin desktop map screenshots were visually reviewed.
- `git diff --check`: passed.

The unfiltered legacy browser suites were attempted and contain outdated non-Campus assertions about Home service cards and Lost & Found being Coming Soon. Campus-only mode excludes those unrelated assertions while preserving them for existing full-suite runs. A legacy distance fixture was isolated in a fresh document to prevent prior page listeners from overwriting its results.

## Limitations

GPS movement was simulated; real-device walking and permissions still need field testing. Estimates end at the saved walking-path endpoint and exclude the gap to the building entrance and from the origin to the path. Closely parallel paths or crossings can remain ambiguous for GPS projection. No spoken directions or turn instructions were added.

The configured Azure database was unavailable during live-page testing. Browser pages were verified using a temporary local preview and disposable Campus test data; production/application data was not seeded or migrated. The preview was stopped and its disposable database removed after verification.
