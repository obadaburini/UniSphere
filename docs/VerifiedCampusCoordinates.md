# Verified campus coordinate update — 2026-09-17

## Structure and changes

Buildings own primary codes plus optional BuildingCodes, BuildingContents and
BuildingAliases. Floors belong to buildings; rooms belong to floors. Rooms do not
identify an individual building code within a shared building.

Previously أ/ب shared Farouq, and د/هـ shared Khwarizmi. The inspected LocalDB
Farouq had no floors or rooms. The transactional startup seeder now retains the
original Farouq ID for أ and converts the secondary ب code to a new building's
primary code. The old BuildingCode representation is removed before insertion to
satisfy the existing code-ownership triggers. The code itself remains available.
Existing faculty and alias records stay on their original IDs and building; no
unverified wing assignments are invented or copied to ب. A `Farouq B` search
alias is seeded for the new building. Existing names, including ق, are preserved.

Khwarizmi intentionally has two codes in the existing directory. Its shared
record receives د's coordinate; هـ continues identifying that same record. This
does not assert a separately verified location for هـ.

On an older database with shared Farouq floors, or applicable building seed
exclusions, automatic splitting is skipped with a diagnostic. The shared
coordinates and relationships are retained. Such a database needs verified floor,
room, and navigation ownership before splitting. This limitation did not apply to
the databases updated during this task.

Verified coordinates replace older values on startup, including previously
non-null coordinates. Repeated seeding does not duplicate records. Intentional
seed exclusions are respected. Admin edits to these verified coordinates will be
reset by the next startup; change the authoritative seed when adopting a future
verified correction. No schema change or migration was required.

## Saved records

| Code | Reference key | LocalDB ID | Configured Development DB ID | Latitude | Longitude |
|---|---|---:|---:|---:|---:|
| أ | zarqa-farouq | 14 | 1 | 32.060526 | 36.156108 |
| ب | zarqa-farouq-b | 32 (new) | 9 (new) | 32.059900 | 36.155890 |
| د / هـ | zarqa-khwarizmi | 15 | 2 | 32.058942 | 36.155241 |
| ل | zarqa-l | 16 | 3 | 32.059412 | 36.156550 |
| ز | zarqa-technical | 21 | 8 | 32.058226 | 36.153927 |
| ص | zarqa-sad | 17 | 4 | 32.059852 | 36.157694 |
| ط | zarqa-dentistry | 19 | 6 | 32.057875 | 36.152122 |
| ت | zarqa-t | 20 | 7 | 32.058038 | 36.154610 |
| ق | zarqa-kasasbeh | 18 | 5 | 32.05785927684588 | 36.1557267290934 |

Normal Development startup uses an Azure SQL connection supplied through user
secrets, overriding the checked-in LocalDB setting. That startup applied the seed
to the configured Development database. The verification app was then restarted
with an explicit LocalDB override, and LocalDB was also updated and checked.
Each database received eight coordinate updates and one new ب building plus its
search alias. LocalDB BuildingCode ID 4 became the new building's primary code;
BuildingCode ID 5 (هـ → building 15) was retained. No rooms or floors were added
to either database by the seed. Integration test fixtures were rolled back.

## Files changed for this task

- `UniSphere/Data/ZarqaCampusSeeder.cs`
- `UniSphere/Services/CampusDirectory.cs` (reference grouping only)
- `tests/UniSphere.CampusChecks/Program.cs` (reference count only)
- `tests/UniSphere.CampusChecks/RealCampusChecks.cs`
- `tests/UniSphere.CampusChecks/VerifiedCoordinateChecks.cs` (new)
- `docs/VerifiedCampusCoordinates.md` (new)

Pre-existing Google Maps, view, JavaScript, test and workflow changes were
preserved. No coordinates were added to JavaScript. No Git commit, push, merge,
or branch switch was performed.

## Verification

- `dotnet clean UniSphere/UniSphere.csproj`: succeeded, 0 warnings, 0 errors
  after releasing the existing local development process's locked binaries.
- `dotnet build UniSphere/UniSphere.csproj`: succeeded, 0 warnings, 0 errors.
  NuGet restore required access outside the network-restricted sandbox.
- Campus integration suite: all 240 checks passed in a rollback transaction.
  Includes exact saved doubles for all nine codes, repeat seeding, preserved IDs,
  faculties and aliases, safe splitting guard, Room Finder examples, search,
  building details, Admin operations, authentication and navigation relationships.
- Razor render suite: all 95 checks passed, including Campus and Admin views.
- Lost & Found suite: all 211 checks passed in its isolated test database.
- Read-only Google Maps/Directory/Room Finder suite: all 44 checks passed.
- Standalone headless Chrome navigation fixture: all 11 checks passed, including
  selection, external links, missing coordinates and room destination behavior.
  The broader Node-based browser suite could not run because Node was unavailable.
- Live HTTP smoke checks: Home, Campus, Directory, Map, Room Finder, Login and
  Register returned successfully. All nine marker and selected-destination
  coordinates were checked, alongside rendered View on Map, Get Directions and
  Open in Google Maps links. The map and links consume stored Building coordinates.

Room Finder retains its existing behavior for unregistered rooms: it identifies
the building and derives the floor from the supplied number without creating a
room. No external Google Maps route or real-world GPS journey was tested.

No manual SQL or migration step is needed. Other installations apply the update
on normal startup, subject to the shared-floor guard described above.
