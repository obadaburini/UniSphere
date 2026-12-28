# External Google Maps navigation

Historical implementation note: the unused external-link helper `GoogleMapsLinks.cs`, its `campus-google-maps.js` renderer and the obsolete standalone browser fixture were removed on 2026-11-04. Optional Google tile layers remain available behind configuration; campus navigation currently uses internal routes. See [the security hardening notes](SECURITY_HARDENING_2026-11-04.md) for current behavior. The implementation and commands below describe the earlier feature.

The existing MVC CampusController, EF Core ApplicationDbContext, CampusDirectory and RoomFinderService remain in use. Directory search reads building names, primary/additional codes, aliases and faculty/content records. Room Finder resolves the stored building first and retains its existing registered-room lookup or explicitly labelled floor-number interpretation. Leaflet/OpenStreetMap remains the embedded map; existing map controls, floor navigation and Admin coordinate editing remain in place.

## Changes

- `UniSphere/Services/GoogleMapsLinks.cs`: validates coordinate pairs and generates culture-independent, URL-encoded Google Maps links.
- `UniSphere/Services/CampusDirectory.cs`: exposes computed links on the existing destination DTO, including room destinations using their building coordinates.
- `UniSphere/Views/Campus/_GoogleMapsActions.cshtml`: shared accessible external buttons and missing-location message.
- `UniSphere/Views/Campus/Directory.cshtml`, `Building.cshtml`, `FindRoom.cshtml`, `Location.cshtml`: show both actions and retain internal View on Map links.
- `UniSphere/Views/Campus/_Map.cshtml`, `_MapScripts.cshtml`: provide generated links to embedded-map markers and load the shared browser renderer.
- `UniSphere/wwwroot/js/campus-google-maps.js`: renders the two external actions safely using DOM elements.
- `UniSphere/wwwroot/js/campus-map.js`: adds actions to embedded-map marker popups, including the Campus landing page.
- `UniSphere/wwwroot/js/campus-finder.js`: adds actions to the selected building/search result. Removes browser-side name/code coordinate overrides and fallback building records so saved data remains authoritative. Also handles clearing location with no selected destination safely.
- `tests/UniSphere.CampusChecks/GoogleMapsChecks.cs`, `Program.cs`, `UiRenderChecks.cs`, `google-maps-browser.html`: URL, read-only database, view and browser regression checks.

## URL formats

```text
https://www.google.com/maps/dir/?api=1&destination=LATITUDE%2CLONGITUDE
https://www.google.com/maps/search/?api=1&query=LATITUDE%2CLONGITUDE
```

Coordinates use invariant decimal formatting; the comma is encoded as `%2C`. Neither building names nor room numbers are sent. Origin is omitted so Google Maps can choose the current device location when available or ask for a starting point. All external links use `target="_blank" rel="noopener noreferrer"`. Google handles routing and navigation.

No API key, Google Maps JavaScript API, Google Cloud project, billing, secrets or configuration is required. See [Google's Maps URLs documentation](https://developers.google.com/maps/documentation/urls/get-started).

Missing, incomplete, non-finite or out-of-range coordinates produce no Google links and display: “This building has not been positioned on the campus map yet.” Building details remain available. Selecting an unpositioned building removes links from the previous selection. Room Finder's View on Map deep link continues to select the resolved building; Google actions use that same building's coordinates and explicitly describe building-level navigation.

No database/schema/migration, entity, seed mapping, Admin save workflow, authentication or unrelated module changes were made. Tests accessed existing campus data read-only; view/browser fixtures were never stored. Existing startup seeding was inspected but not changed or invoked by these tests. No Git commit, push, merge or branch switch was performed.

## Verification

- `dotnet clean UniSphere/UniSphere.csproj`: succeeded, 0 warnings/errors.
- `dotnet build UniSphere/UniSphere.csproj`: succeeded, 0 warnings/errors.
- Existing Campus checks: 77 passed, including authorization and antiforgery checks.
- Razor rendering checks: 95 passed, including Campus landing/map/directory, building and room details, Room Finder, Home, Login, Lost & Found landing, and Admin Campus pages. Both valid and missing coordinates were checked in all four server-rendered action areas.
- Read-only Google Maps checks: 44 passed, including URL encoding under en-US/fr-FR/ar-JO, invalid/boundary coordinates, existing building/alias/faculty search and all seven requested examples: أ/105, ب/205, د/305, هـ/101, ل/207, ق/315, ط/105.
- Headless Chrome: 11 passed using the actual finder and action-rendering scripts with isolated fetch/Leaflet adapters. Verified deep-link selection, saved coordinates overriding no names/codes, both URLs, safe tabs, search selection, removal of stale links, room-to-building navigation and selection/location clearing without JS errors.
- `git diff --check`: passed.

The tests did not perform a live Google navigation journey, load real map tiles in the browser fixture, submit an Admin coordinate save, or perform a full login session. These remain manual end-to-end checks; rendering and existing authorization checks passed. Full Lost & Found workflows were not re-exercised; its code was untouched and its landing view rendered successfully.

## Before manual testing

Run UniSphere using its existing database configuration. No migration or Google setup is needed. Open Campus Map or use Room Finder, select View on Map, and try both Google actions. Google Maps needs an internet connection; its location permission may be requested for directions. For an unpositioned building, an Admin can enter verified coordinates and explicitly Save Changes using the existing form. Do not add guessed coordinates.

Repeat automated checks from the repository root:

```text
dotnet run --project tests/UniSphere.CampusChecks
dotnet run --project tests/UniSphere.CampusChecks -- --ui-render
dotnet run --project tests/UniSphere.CampusChecks -- --google-maps-read-only
```

The read-only check uses the existing LocalDB UniSphereDb connection by default; set `UNISPHERE_CHECK_CONNECTION` if using another existing database. The browser fixture is `tests/UniSphere.CampusChecks/google-maps-browser.html`; its result appears on the page. Build and test logs are under `artifacts/google-maps-*`.
