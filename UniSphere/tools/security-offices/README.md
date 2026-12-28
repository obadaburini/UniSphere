# Lost & Found security offices

The existing `/Admin/LostAndFound/Setup` entry now manages offices. Only the existing LostFoundAdmin and SuperAdmin roles can add, edit, activate, deactivate, or safely delete them. Names and map-selected coordinates are required; room code and faculty text are optional. Student forms show active offices and do not select one automatically.

The module currently reports **found** items (including found university cards); it has no separate normal lost-item submission. No new office requirement is added to another module. Selecting an office records an intended handover location and leaves the existing Available/Delivered workflow intact.

## Database deployment

`20261102112116_ManageSecurityOffices` was **applied successfully on 2026-11-02** to the explicitly authorized configured application database, `unisphere-sql-server.database.windows.net / UniSphereDb`. It changes only SecurityOffices and LostAndFoundItems:

- Adds nullable Latitude, Longitude, RoomCode and Faculty, plus IsActive and a coordinate check constraint.
- Makes the existing SecurityOfficeId relationship nullable, retaining restrictive deletion and existing IDs/assignments.
- Existing offices start inactive because their exact coordinates are unknown. An administrator must edit each office to locate and activate it. No coordinates are fabricated.
- Old reports, including those without an office or with an inactive office, remain readable and editable. Inactive assignments can be retained on edit but never newly assigned.
- Rollback refuses to discard reports whose nullable assignment cannot be represented by the old schema.

The existing three reports and one office were verified unchanged using counts and content digests. The formerly failing student projection and full admin office query both executed successfully against that database after the migration. Other deployment databases still require their own reviewed migration. No application startup migration or data seeding was added.

## Map isolation

The admin picker and the report's OfficeLocation page reuse Leaflet and the existing satellite layer. They do not load the main campus markers, walking paths, navigator destinations, or directory entries. The location page resolves an office through a report visible to the current user and shows one temporary marker. Returning to report details closes that map. Popup names are inserted as text.

## Checks

From the application directory:

```powershell
dotnet build --no-restore
node tools/security-offices/map-checks.cjs
node tools/security-offices/run-checks.cjs
```

The integration runner creates a unique, guarded `UniSphereOfficeChecks_<GUID>` LocalDB database using EnsureCreated, then removes only that test database. It never applies migrations or reads the configured application connection string. LocalDB must be accessible to the executing Windows account. Image storage and authentication are test fixtures; controllers, Razor views, SQL constraints, authorization, antiforgery and the reporting workflow are real.

Latest verification: 87 focused integration checks, 48 map/form-restoration/localization checks, 316 existing Razor UI checks, 149 compiled authentication layout checks and 24 existing theme checks. The earlier 235 Campus checks also passed before this repair. The build retains the pre-existing ImageSharp license warning. Browser visual inspection and live map-tile availability were not tested; mobile/dark-mode behavior uses the existing shared theme tokens and responsive rules.

See [REPAIR_REPORT.md](REPAIR_REPORT.md) for the verified database repair. The effective application connection points to Azure SQL and its only pending migration was the office migration. The separate stale project-local LocalDB database was left unchanged. The database helper requires `--configured-app` to access the pinned configured Azure target; `--apply` remains a separate explicit operation.
