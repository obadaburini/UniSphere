# Campus Navigation upgrade

## Changes

Home now presents Campus Navigation, Transportation, and Lost & Found (coming soon), with campus and transportation calls to action. Existing Identity and Transportation controllers are preserved. The navigation provides Campus Map and Find Room links; Lost & Found remains disabled.

Campus search supports partial room numbers/names, floor names, building names/codes, and room-type aliases. Active buildings also appear independently of room results. Empty and excessive-length queries have explicit handling. Public Building → Floor → Room pages enforce active ancestors.

Leaflet/OpenStreetMap displays only valid active building coordinates, fits multiple markers, and zooms to a single marker. Popups link to building details and rooms. Use My Location requests a single position only on click; denial is handled without breaking the map. Browser geolocation needs a secure context (HTTPS or localhost). Map assets and tiles need internet access.

Floor plans render normalized nodes and server-calculated route polylines. The new floor-specific Dijkstra entry point rejects paths outside the selected floor; the existing general routing entry point remains available. Accessible mode uses only accessible edges and shows an explicit unavailable-route message. There is no indoor location tracking.

Admins can create/edit points by clicking the floor image or entering coordinates, and optionally associate a room from that floor. Coordinate validation accepts only finite values between 0 and 1. Edges require distinct endpoints on the same floor and a finite positive distance. Edges are directed: create the reverse edge when travel is allowed both ways. Existing cross-floor edges remain intact.

Building and floor forms accept JPG/JPEG, PNG, and WebP files up to 5 MB. Server checks enforce extension, size, and file signature; files receive unique GUID names under `wwwroot/uploads/campus/buildings` or `floors`. Directories are created automatically and must be writable by the application. No upload preserves the existing image. Replacement retains the old file to avoid breaking other references; administrators may archive unreferenced files separately. Newly uploaded files are removed if the database save fails. Uploaded content is excluded from Git and should be backed up with the database.

## Files created

- `UniSphere/Areas/Admin/Controllers/CampusMapController.cs`
- `UniSphere/Areas/Admin/Views/CampusMap/{_ViewImports,Index,PointForm,EdgeForm}.cshtml`
- `UniSphere/Services/{CampusImageStorage,CampusPlanService}.cs`
- `UniSphere/Views/Campus/{Building,_RoutePreview}.cshtml`
- `UniSphere/wwwroot/js/{campus-point-selector,campus-upload,floor-plan}.js`
- `tests/UniSphere.CampusChecks/{AdvancedCampusChecks.cs,browser-checks.cjs}`
- `docs/CampusNavigationUpgrade.md`

## Files modified for this upgrade

- `.gitignore`, `docs/CampusNavigation.md`
- `UniSphere/Program.cs`
- `UniSphere/Controllers/CampusController.cs`
- `UniSphere/Areas/Admin/Controllers/CampusController.cs`
- `UniSphere/Models/Campus/CampusEntities.cs` (coordinate validation only)
- `UniSphere/ViewModels/Campus/CampusViewModels.cs`
- `UniSphere/Services/CampusNavigationService.cs`
- `UniSphere/Views/Home/Index.cshtml`, `UniSphere/Views/Shared/_Layout.cshtml`
- `UniSphere/Views/Campus/{Index,Floor,Location,_Map,_FloorPlan}.cshtml`
- `UniSphere/Areas/Admin/Views/Campus/{BuildingDetails,BuildingForm,FloorDetails,FloorForm}.cshtml`
- `UniSphere/wwwroot/js/campus-map.js`, `UniSphere/wwwroot/css/ui.css`
- `tests/UniSphere.CampusChecks/Program.cs`

Earlier interface improvements remain in the working tree, including Transportation, Account, Dashboard, shared layout, and Campus management views. They have not been reverted or committed.

## Schema and verification

No migration was created for this upgrade. EF reports no pending model changes; the existing `AddCampusNavigation` migration is still the required foundation.

Verification completed: 106 code/database checks and 26 Chrome checks. Database checks use a rolled-back transaction and uploads use temporary storage. Checks cover search, active hierarchy, authorization attributes, normalized coordinates, upload rejection/storage, floor-confined and accessible routing, and preservation of the general route service. Chrome checks cover public page widths of 390 and 1440 pixels, real Leaflet loading, and isolated client-script fixtures for location denial, point selection, and route drawing. Authenticated admin workflows were checked through controllers; a complete signed-in browser walkthrough remains a useful acceptance check.

```powershell
dotnet build UniSphere.sln --no-restore
dotnet ef migrations has-pending-model-changes --project UniSphere --no-build
dotnet run --project tests/UniSphere.CampusChecks -- --database
# In another terminal while the application is running on port 5188:
node tests/UniSphere.CampusChecks/browser-checks.cjs
```

## Manual acceptance

1. Run `dotnet run --project UniSphere`. No new database update is needed if the foundation migration is already applied.
2. Sign in with an existing Admin account. Add/edit a building with real coordinates and upload an image; add/edit a floor and upload its plan.
3. Add rooms, then open Manage Navigation. Add an entrance, hallway, and room points by clicking the plan. Associate the destination with its room.
4. Connect points with positive-distance edges. Add reverse edges for return travel and set accessibility based on the actual campus route.
5. Open the public room page, choose Show on Floor Map, select a starting point, and preview the route. Test Accessible Route with and without a connected accessible path.
6. Try building/room/type searches, map popups, location permission denial, and the existing Transportation and account flows with your own roles/data.

Real campus images, coordinates, and graph connections must be supplied by administrators; invented university data is not seeded. No Lost & Found backend, AI, bus GPS, or new authentication system was added. No commit, push, or merge was performed.
