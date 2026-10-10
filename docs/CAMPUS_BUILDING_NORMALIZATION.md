# Campus building normalization — 2026-10-10

## Result and database safety

The configured database was inspected and normalization was applied only after transactional preservation, lookup, and idempotency checks passed. Trial merges and synthetic fixtures were rolled back. No records, databases, image files, or old migrations were deleted. No Git commit, push, merge, or branch switch was performed.

1. **Before:** Farouq had primary أ / ID 1 and separate ب / ID 9 physical records. Student views grouped them using reference data; Admin showed both records and only the primary code on each card.
2. **Now:** One physical Farouq record supplies Admin, Directory, Navigator, suggestions, and code lookups. Codes are أ / ب and faculties/entities come from persisted relationships.
3. **Canonical:** Existing أ / ID 1, `zarqa-farouq`. The canonical name and valid metadata were retained.
4. **Coordinates:** Latitude `32.060526`, longitude `36.156108` were preserved exactly. Coordinates were never averaged or substituted from ب.
5. **Image:** The canonical database `ImagePath` was null. The existing `images/campus/farouq-building.jpg` fallback remains the image. Directory now also honors a custom canonical image reference when present. A transactional fixture verified that a custom image path survives normalization.
6. **Duplicate:** ID 9 was retained as an inactive archive, with `Code=merged-9` and `ReferenceKey=merged-building-1`. Its name, original coordinates, image reference, description, and creation metadata remain recoverable. It no longer appears as a physical card or destination. Legacy building-ID links resolve to ID 1; archives cannot be reactivated or edited through ordinary building actions.
7. **Transferred data:** ID 9 had one alias, which was transferred while retaining its ID. It had zero additional codes, content/faculty records, or entrances. A new additional-code row gives ID 1 ownership of ب. General merge logic also transfers additional codes, noncolliding contents, aliases, and entrances. Colliding faculty/alias rows remain on the inactive archive to retain their IDs and metadata; active status is reflected on the canonical equivalent. Seed-key collisions are handled without dropping records. Entrance graph nodes are unchanged. The current SQL foreign keys were inspected: BuildingCodes, BuildingContents, BuildingAliases, CampusEntrances. Floors and rooms are absent from the current EF model.
8. **Codes:** The existing schema is reused: primary code remains in `Buildings.Code`; secondary codes are separate `BuildingCodes` rows referencing the same canonical building. SQL ownership triggers remain enabled. Both أ and ب resolve to ID 1.
9. **Khwarizmi:** Existing د / ID 2 remains canonical, with هـ as an additional code, displaying د / هـ. It was already one physical record in the inspected database. A rollback-only split-wing fixture verified merging a separate هـ record, preserving faculty/alias IDs, colliding metadata, and entrance nodes. Both codes resolve to ID 2.
10. **Seeder:** Normalizes legacy duplicates under the existing serializable transaction and application lock before filling reference data. Archives are excluded from subsequent seeding. Repeated seeding was verified idempotent. A missing primary record causes a safe failure instead of adopting secondary coordinates. Intentional seed exclusions remain supported.
11. **Migrations:** None created or modified; no schema change was needed.
12. **Files changed:**
    - `UniSphere/Data/CampusBuildingNormalizer.cs` (new)
    - `UniSphere/Data/ZarqaCampusSeeder.cs`
    - `UniSphere/Services/CampusDirectory.cs`
    - `UniSphere/Services/CampusDeletionService.cs`
    - `UniSphere/Controllers/CampusController.cs`
    - `UniSphere/Areas/Admin/Controllers/CampusController.cs`
    - `UniSphere/Areas/Admin/Controllers/CampusDirectoryController.cs`
    - `UniSphere/Areas/Admin/Controllers/DashboardController.cs`
    - `UniSphere/Areas/Admin/Views/Campus/Index.cshtml`
    - `UniSphere/Views/Campus/Directory.cshtml`
    - `tests/UniSphere.CampusChecks/BuildingNormalizationChecks.cs` (new)
    - `tests/UniSphere.CampusChecks/Program.cs`
    - `tests/UniSphere.CampusChecks/GoogleMapsChecks.cs`
    - `tests/UniSphere.CampusChecks/RealCampusChecks.cs`
    - `tests/UniSphere.CampusChecks/UiRenderChecks.cs`
    - `docs/CAMPUS_BUILDING_NORMALIZATION.md` (new)
13. **Verification:** Targeted SQL normalization checks passed, including canonical coordinates/image, record preservation, all four code lookups, one destination per building, idempotency, split-Khwarizmi relationships, and seed-key/name conflicts. Existing read-only Google Maps grouping checks passed. All 202 Razor UI checks passed, including bilingual rendering, Admin pages, Navigator, account pages, Lost & Found views, theme initialization, and culture/antiforgery behavior. The UI fixture now supplies the entrance collections expected by the existing controller. The general CampusChecks run stopped in the existing image-upload fixture because its PNG could not be decoded; that broader suite is not reported as passing. Full interactive Google Maps, geolocation, login, and Lost & Found workflows were not manually exercised.
14. **Build:** Requested clean and build commands succeeded with zero warnings and zero errors. `git diff --check` passed.

## Repeating checks

Run from the repository root:

```powershell
dotnet run --project tests/UniSphere.CampusChecks -- --building-normalization
dotnet run --project tests/UniSphere.CampusChecks -- --google-maps-read-only
dotnet run --project tests/UniSphere.CampusChecks -- --ui-render
dotnet clean UniSphere/UniSphere.csproj
dotnet build UniSphere/UniSphere.csproj
```

Normalization checks use the configured connection (or `UNISPHERE_CHECK_CONNECTION`), inspect existing foreign keys, and roll back test transactions by default. The explicitly supplied `--apply` option applies normalization only after its verification checks pass. Normal application startup also performs idempotent normalization through the campus seeder.
