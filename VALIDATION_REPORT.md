# UniSphere validation ? 2026-10-03

Existing working changes were preserved. No push or merge was performed.

## Changes completed in this continuation

- UniSphere/Data/StudentAccountCleanup.cs: reject apply digests before database access; keep read-only impact reporting, digest, foreign-key inspection, and anonymous-history exclusion.
- tests/UniSphere.LostAndFoundChecks/Program.cs: correct OCR-call baseline; exercise eight-digit authenticated uploader and tampered POST values; reject invalid reviewed owner numbers; assert read-only cleanup instead of deleting accounts.
- tests/UniSphere.LostAndFoundChecks/UploaderMigrationChecks.cs: migrate a disposable database from the prior migration, with existing anonymous submission and driver profile; verify preservation, column lengths, all foreign keys and delete actions, and no pending migrations.
- tests/UniSphere.CampusChecks/RealCampusChecks.cs: update expected authorization to SuperAdmin/CampusAdmin.
- UniSphere/Data/DbInitializer.cs: remove trailing whitespace.

## Migration

Existing untracked migration retained: 20261002181807_ExpandUploaderStudentNumber, with designer and snapshot. No additional migration created. Up only widens LostAndFoundItems.StudentUniversityNumber from nvarchar(9) to nvarchar(254); card-owner number stays nvarchar(9). Every foreign key and its delete action remained identical in LocalDB.

## Exact final results

- dotnet build -m:1: succeeded, 0 warnings, 0 errors.
- dotnet test --no-build -m:1: exit 0; these projects are executable check suites, so this command alone does not execute their checks.
- dotnet run --project tests/UniSphere.LostAndFoundChecks --no-restore: all 402 checks passed (artifacts/lost-found-final.txt).
- dotnet run --project tests/UniSphere.CampusChecks -- --isolated-localdb: all 502 checks passed (artifacts/campus-final.txt).
- dotnet run --no-build --project tests/UniSphere.CampusPathChecks -- --isolated-localdb: 125 checks passed (artifacts/campus-path-final.txt).
- readiness-checks.cjs: 8 passed.
- document-processing-checks.cjs: 9 passed.
- camera-browser-checks.cjs: 444 passed (artifacts/browser-results.txt).
- CampusPathChecks/browser-checks.cjs: 73 passed (artifacts/routing-browser-results.txt).

JavaScript checks used the Node executable bundled with Visual Studio. LocalDB and Chrome required sandbox escalation. Earlier compiler-lock, stale-test, and migration-query failures were corrected before the final runs.

## Email and ownership

Uploader is derived from authenticated account email; eight- and nine-digit numeric local parts at @zu.edu.jo are supported. Domain matching is exact after trimming and lowercasing. Reviewed card-owner number retains exactly nine numeric digits. Tests cover OCR corrections, stolen/replayed review tokens, report ownership, antiforgery, tampered uploader/owner/status values, admin role restrictions, and existing card/general report workflows.

## Data and blockers

Only uniquely named disposable LocalDB test databases were created, populated, migrated, and removed. No configured Azure database command was run. No existing or production accounts were deleted; no production data was changed. Existing anonymous submissions and driver profiles survived the migration test. Cleanup apply is disabled before any database access.

Configured Azure database availability remains an external blocker for its impact report and deployment verification. Live Azure OCR was not contacted; OCR provider checks used deterministic HTTP fixtures. No build or local verification blocker remains.

## Complete working-tree file list

This list includes pre-existing changes and helper scripts, which were retained:

```text
 M UniSphere/Areas/Admin/Controllers/CampusController.cs
 M UniSphere/Areas/Admin/Controllers/CampusDeleteController.cs
 M UniSphere/Areas/Admin/Controllers/CampusDirectoryController.cs
 M UniSphere/Areas/Admin/Controllers/DashboardController.cs
 M UniSphere/Areas/Admin/Controllers/LostAndFoundController.cs
 M UniSphere/Areas/Admin/Views/LostAndFound/Details.cshtml
 M UniSphere/Constants/RoleNames.cs
 M UniSphere/Controllers/AccountController.cs
 M UniSphere/Controllers/BusRoutesController.cs
 M UniSphere/Controllers/BusesController.cs
 M UniSphere/Controllers/CampusPathsController.cs
 M UniSphere/Controllers/CampusRoutingController.cs
 M UniSphere/Controllers/DriversController.cs
 M UniSphere/Controllers/HomeController.cs
 M UniSphere/Controllers/LostAndFoundController.cs
 M UniSphere/Controllers/StationsController.cs
 M UniSphere/Controllers/TripsController.cs
 M UniSphere/Data/DbInitializer.cs
 M UniSphere/Data/Migrations/ApplicationDbContextModelSnapshot.cs
 M UniSphere/Models/LostAndFound/LostAndFoundItem.cs
 M UniSphere/Program.cs
 M UniSphere/Resources/SharedResource.ar.resx
 M UniSphere/Resources/SharedResource.resx
 M UniSphere/Services/LostAndFound/LostAndFoundWorkflow.cs
 M UniSphere/ViewModels/Account/RegisterViewModel.cs
 M UniSphere/ViewModels/LostAndFound/LostAndFoundViewModels.cs
 M UniSphere/Views/BusRoutes/Details.cshtml
 M UniSphere/Views/BusRoutes/Index.cshtml
 M UniSphere/Views/Buses/Details.cshtml
 M UniSphere/Views/Buses/Index.cshtml
 M UniSphere/Views/Campus/Map.cshtml
 M UniSphere/Views/Campus/_MapScripts.cshtml
 M UniSphere/Views/Campus/_WalkingPathEditor.cshtml
 M UniSphere/Views/Home/Index.cshtml
 M UniSphere/Views/Home/LostFound.cshtml
 M UniSphere/Views/LostAndFound/Form.cshtml
 M UniSphere/Views/Shared/_CampusNav.cshtml
 M UniSphere/Views/Shared/_Layout.cshtml
 M UniSphere/Views/Shared/_ValidationScriptsPartial.cshtml
 M UniSphere/Views/Stations/Details.cshtml
 M UniSphere/Views/Stations/Index.cshtml
 M UniSphere/Views/Trips/Details.cshtml
 M UniSphere/Views/Trips/Index.cshtml
 M UniSphere/Views/_ViewImports.cshtml
 M UniSphere/Views/_ViewStart.cshtml
 M UniSphere/wwwroot/js/lost-and-found.js
 M tests/UniSphere.CampusChecks/GoogleMapsChecks.cs
 M tests/UniSphere.CampusChecks/Program.cs
 M tests/UniSphere.CampusChecks/RealCampusChecks.cs
 M tests/UniSphere.CampusChecks/UiRenderChecks.cs
 M tests/UniSphere.CampusChecks/VerifiedCoordinateChecks.cs
 M tests/UniSphere.CampusPathChecks/Program.cs
 M tests/UniSphere.LostAndFoundChecks/BrowserChecks.js
 M tests/UniSphere.LostAndFoundChecks/Program.cs
?? .account_changes.py
?? .admin_changes.py
?? .cleanup_changes.py
?? .fix_changes.py
?? .fix_checks.py
?? .more_checks.py
?? .test_changes.py
?? .workflow_changes.py
?? UniSphere/Areas/Admin/Controllers/UsersController.cs
?? UniSphere/Areas/Admin/Views/Users/Create.cshtml
?? UniSphere/Areas/Admin/Views/Users/Index.cshtml
?? UniSphere/Data/Migrations/20261002181807_ExpandUploaderStudentNumber.Designer.cs
?? UniSphere/Data/Migrations/20261002181807_ExpandUploaderStudentNumber.cs
?? UniSphere/Data/StudentAccountCleanup.cs
?? UniSphere/Services/StudentEmail.cs
?? UniSphere/ViewModels/Admin/AdminUserForm.cs
?? tests/UniSphere.LostAndFoundChecks/UploaderMigrationChecks.cs
```
