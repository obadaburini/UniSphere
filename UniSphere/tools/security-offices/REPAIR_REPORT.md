# Security office database repair - 2026-11-02

The running application queried RoomCode, Faculty, Latitude and Longitude from SecurityOffices before the matching migration was applied to its actual database. Build and isolated tests alone did not repair that deployed schema mismatch.

## Applied repair

- Context: ApplicationDbContext.
- Actual configured server: tcp:unisphere-sql-server.database.windows.net,1433.
- Database: UniSphereDb.
- Previous migration: 20261029051605_EnhanceMaintenanceReports.
- Only pending migration: 20261102112116_ManageSecurityOffices.
- This migration was inspected and applied successfully to the explicitly authorized configured application database.
- It adds Faculty, RoomCode, Latitude, Longitude and IsActive, adds the location constraint, and makes the existing report office relationship nullable. It does not drop tables or delete report/office records.

## Verification against the actual database

- Three existing reports and one office remained present.
- Existing report content and office IDs/names matched their pre-migration content digests.
- All five office columns exist.
- The report office FK is nullable and retains restrictive deletion.
- The coordinate check constraint is enabled and trusted.
- EF migration history contains the office migration; the EF snapshot matches the model.
- The exact StudentProjection used by the previously failing LostAndFoundController.Index query executed successfully.
- The full admin security-office query executed successfully.
- The build passed with the existing ImageSharp license warning.

Existing offices remain inactive until an administrator records their real location and activates them. No location was invented, report status changed, or physical handover assumed.

The unrelated stale LocalDB UniSphereDb instance was not migrated. Authentication behavior, roles, routes and campus coordinates were not changed. No startup auto-migration, commit or push was added.

## Explicit database helper modes

The helper defaults to inspection. --project-local selects the project-local connection; --configured-app explicitly permits only the pinned configured Azure UniSphereDb target after environment and database identity checks. --apply is additionally required for mutation. Unexpected pending migrations or destructive generated SQL cause refusal. Database credentials and report contents are never printed.
