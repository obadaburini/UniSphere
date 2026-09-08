# Campus Navigation foundation

The foundation has been extended with uploads, interactive floor plans, and an admin graph editor. See [Campus Navigation upgrade](CampusNavigationUpgrade.md) for the current workflow and verification report. Descriptions below of missing upload/editor features describe the original foundation only.

Campus is available at `/Campus`; management is at `/Admin/Campus` and requires the existing Admin role. Building details list floors; floor details list and search rooms. All activation changes use protected POST requests. Deactivating a parent hides its descendants from public Campus pages and routing without changing their individual active flags.

## Setup

The migration `20260907210429_AddCampusNavigation` was applied to the existing local development `UniSphereDb` during implementation. For another development checkout/database, run from the solution directory:

```powershell
dotnet ef database update --project UniSphere
dotnet run --project UniSphere
```

Sign in with your existing Admin account and open **Admin Dashboard → Campus Management**. Add buildings, floors, and rooms. Supply both latitude and longitude to display a building marker. Campus data is intentionally not seeded with invented university locations.

Place image files under `UniSphere/wwwroot/images/campus/` (create this folder as needed), and enter paths such as `/images/campus/engineering-floor-2.png`. Image uploads and a graphical map editor are outside this foundation. The map uses Leaflet 1.9.4 and OpenStreetMap; loading the CDN assets and map tiles requires internet access. See the [Leaflet quick start](https://leafletjs.com/examples/quick-start/) for the library setup.

## Navigation graph contract

- `ICampusNavigationService.FindShortestPathAsync(startNodeId, destinationNodeId, accessible, cancellationToken)` returns an ordered list of nodes. Missing, inactive, or unreachable endpoints return an empty list; identical active endpoints return one node.
- Edges are directed. Add a reverse edge for a two-way connection. Distances must be finite and non-negative and use consistent units (for example, meters).
- Accessible mode uses only `IsAccessible` edges. Populate accessibility accurately, including stairs and elevator connections.
- Node coordinates are normalized from 0 to 1, with the origin at the top-left of the floor plan. A shared floor-plan partial includes a matching SVG overlay for future route rendering. No path-rendering UI or graph editor is implemented yet.
- Nodes linked to rooms must belong to the same floor; the composite foreign key enforces this. Edges may connect nodes on different floors, supporting stairs and elevators.
- Building codes and room numbers are case-insensitively unique in their respective scopes. Floor numbers are unique per building. All Campus foreign keys restrict hard deletion.
- Dashboard Active Rooms counts the room's own active flag. Public visibility additionally requires its floor and building to be active.

## Verification

```powershell
dotnet build UniSphere.sln
dotnet run --project tests/UniSphere.CampusChecks
dotnet run --project tests/UniSphere.CampusChecks -- --database
```

The database mode uses the existing LocalDB database, with all test Campus records and test Identity users inside a transaction that is rolled back. To target a different existing development database, set `UNISPHERE_CHECK_CONNECTION`. Do not run against a production database. Database mode requires the migration and the existing Identity roles.

Implementation verification passed 54 checks: weighted and accessible Dijkstra routes, cycles and invalid weights, hierarchy metadata and SQL constraints, case-insensitive search, category search, inactive hierarchy filtering, duplicate validation, Admin authorization, Student registration/login/logout through the existing Account controller, and dashboard counts. HTTP smoke checks returned 200 for Home, Campus, login, and registration; protected Transportation and Admin routes redirected anonymous requests to login. JavaScript syntax was checked with Node.

A visual browser review of populated maps/floor plans and authenticated Admin forms remains manual. Existing Transportation controllers, models, views, historical migrations, and Account functionality were not changed.

## File inventory

Created:

- `UniSphere/Models/Campus/CampusEntities.cs`
- `UniSphere/Data/CampusModelConfiguration.cs`
- `UniSphere/Data/Migrations/20260907210429_AddCampusNavigation.cs` and `.Designer.cs`
- `UniSphere/Services/CampusNavigationService.cs`
- `UniSphere/ViewModels/Campus/CampusViewModels.cs`
- `UniSphere/Controllers/CampusController.cs`
- `UniSphere/Areas/Admin/Controllers/CampusController.cs`
- `UniSphere/Areas/Admin/Views/Campus/`: `_ViewImports`, `Index`, `BuildingForm`, `BuildingDetails`, `FloorForm`, `FloorDetails`, `RoomForm`, and `RoomDetails` Razor files
- `UniSphere/Views/Campus/`: `_ViewImports`, `Index`, `Location`, `Floor`, `_FloorPlan`, `_Map`, and `_MapScripts` Razor files
- `UniSphere/wwwroot/js/campus-map.js`
- `tests/UniSphere.CampusChecks/UniSphere.CampusChecks.csproj` and `Program.cs`
- `docs/CampusNavigation.md`

Modified:

- `UniSphere/Data/ApplicationDbContext.cs`
- `UniSphere/Data/Migrations/ApplicationDbContextModelSnapshot.cs`
- `UniSphere/Program.cs`
- `UniSphere/Areas/Admin/Controllers/DashboardController.cs`
- `UniSphere/ViewModels/Admin/AdminDashboardViewModel.cs`
- `UniSphere/Areas/Admin/Views/Dashboard/Index.cshtml`
- `UniSphere/Views/Shared/_Layout.cshtml`
- `UniSphere/wwwroot/css/site.css`
