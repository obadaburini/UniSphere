# Lost and Found

The module uses the existing Identity `Student` and `Admin` roles, `ApplicationDbContext`, SQL Server migrations, Bootstrap layout, and Admin area. Reporter university numbers belong only to reports. Student edits retain the original reporter number. Ownership always uses the authenticated Identity user ID.

## Shared student feed (2026-09-18)

`/LostAndFound` now lists every available report, newest first (with item ID as a deterministic tie-breaker). Previously both Index and Details used `OwnItems()`, limiting them to the authenticated reporter. The existing compact 3/2/1 card layout is retained, with Add Item opening the unchanged Create flow and a Bootstrap Filter dropdown providing exactly these GET filters:

| Filter | Available reports shown |
| --- | --- |
| `all` (default) | All reporters |
| `mine` | Authenticated `UserId` only |
| `cards` | `IsUniversityCard == true`, all reporters |
| `other` | `IsUniversityCard == false`, all reporters |

Unknown filter values fall back to All Items. Each filter has its own empty message and an active label. Shared Details accepts available items from any reporter; delivered/missing items return 404. Admin retains delivered history. Edit GET/POST and Delete POST still use the original `OwnItems()` authorization query; management buttons appear only when the projected `IsOwner` flag matches the authenticated ID. Antiforgery remains enabled.

The student summary now excludes the reporter number entirely, including for owners on list/details; owners still see it in their existing Edit form and Admin retains it. University-card projections continue to return a null image URL and omit the card-owner number and private storage key. Only name, major, and faculty are projected from extracted owner fields. Normal images remain unchanged. No schema, migration, Admin implementation, upload/storage, AI extraction, SecurityOffice, or workflow changes were needed.

Validation: requested clean and build succeeded (zero warnings/errors after retrying package restore with network access); 290 LostAndFound HTTP/SQL/provider checks, 77 Campus checks, and 95 Razor UI checks passed. The HTTP suite uses two authenticated fixture identities and an isolated temporary database, including cross-user safe viewing, all filters, newest-first sorting, owner actions, denied cross-user writes, student view-model privacy, delivered visibility, and empty states. Existing checks also cover uploads, simulated AI acceptance/rejection, office management, antiforgery, protected-image authorization, Admin search/delivery, and file cleanup. Headless Chrome passed shared/owner/Admin card checks at effective widths 1422, 882, and 504 pixels, including equal heights, no overflow, 3/2/1 columns, and the student Filter dropdown. All 20 existing Create interaction checks passed.

Manual acceptance remains: sign in with two real student accounts and an Admin, repeat the shared-feed/ownership scenario, check narrow mobile devices, and verify live Azure extraction using a clear university card and an invalid/non-card image. Automated provider fixtures do not establish live model accuracy or validate deployment credentials. The application's database and existing records were not modified by these checks.

## Setup

From the repository root, apply the additive migration and configure the existing project user-secrets store:

```powershell
dotnet ef database update --project UniSphere
dotnet user-secrets set "UniversityCardReader:Endpoint" "<https://your-resource-endpoint>" --project UniSphere
dotnet user-secrets set "UniversityCardReader:ModelId" "unisphere-university-card-v2" --project UniSphere
dotnet user-secrets set "UniversityCardReader:ApiKey" "<secret>" --project UniSphere
```

The project already has a UserSecretsId; do not initialize a different one. User secrets load in Development. For deployment, use the equivalent environment variables `UniversityCardReader__Endpoint`, `UniversityCardReader__ModelId`, and `UniversityCardReader__ApiKey` or the host's secret configuration. Do not paste the real key into tracked files, screenshots, logs, or documentation.

Sign in as Admin and open `/Admin/LostAndFound/Setup` to add the actual security offices. No office names are seeded or hardcoded. The page manages security offices only. Both active and delivered reports prevent referenced-office deletion, backed by a restrictive database foreign key.

## Azure reader

`IUniversityCardReader` is implemented by `AzureUniversityCardReader`, consuming the existing model through Azure Document Intelligence REST API `2024-11-30`. It submits the validated image bytes and polls the returned operation URL with a bounded timeout. It does not train models. Redirects are disabled and polling is restricted to the configured endpoint authority so credentials cannot be forwarded to a different host.

Provider fields are exactly `StudentName`, `UniversityNumber`, **`major`**, and `Faculty`. They map to the four distinct card-owner fields. All four are mandatory; the owner number must contain exactly nine ASCII digits and differ from the report's original reporter number. Missing configuration, provider errors, malformed results, missing fields, and timeouts reject the report without fake values. The same validation runs on card-image replacement and normal-to-card conversion. No OCR runs for normal items.

Reference: [Microsoft's Analyze Document From Stream API](https://learn.microsoft.com/en-us/rest/api/aiservices/document-models/analyze-document-from-stream?view=rest-aiservices-v4.0%20%282024-11-30%29).

## Images and privacy

Uploads allow JPG/JPEG, PNG, and WebP, with extension/signature checks and a 5 MB byte limit. Generated filenames are independent of client filenames. Normal images use `wwwroot/uploads/lost-and-found`; university cards use `App_Data/LostAndFound`, outside the static web root. Both directories are ignored by Git. Preserve these directories in deployment storage/backups and grant the application account read/write access.

Only `/Admin/LostAndFound/CardImage/{id}` serves private images, with Admin authorization, `no-store`, and `nosniff`. Students receive 403 (anonymous callers receive 404) with the application's cookie scheme. Student list/details show the extracted owner name, major, and faculty. Their projections exclude the card-owner university number and private image paths entirely. Admin pages are not cached. Private storage keys are never rendered in student HTML.

Changing either direction between card and normal item requires a new image. In particular, a card's existing image is never moved into public storage when the answer changes to No. Successful replacements remove the old image; failed saves remove the new image and retain the old one. OCR runs in memory before any file is persisted. Deletes are POSTs protected by antiforgery and remove files only after database deletion succeeds. Cleanup accepts only generated keys within module storage and rejects traversal, absolute paths, and filesystem links. A cleanup permission failure is logged without paths or personal data and requires an operator to correct storage permissions.

Row versions reject stale edits and concurrent database changes. Admin search filters item ID, reporter number, and card-owner number in EF before materialization. Delivered is a retained status, and only active reports appear on the student's list.

## Checks

```powershell
dotnet build UniSphere.sln
dotnet run --project tests/UniSphere.LostAndFoundChecks
dotnet ef migrations has-pending-model-changes --project UniSphere
```

The LostAndFound executable checks the real HTTP pipeline, Razor views, authorization, antiforgery, SQL Server migrations and persistence, file storage and cleanup, and simulated Azure responses. It uses LocalDB by default. `UNISPHERE_CHECK_CONNECTION` can select a test SQL Server; its database name is replaced with a unique `UniSphereLostAndFoundChecks_<guid>` database. The runner creates and removes only that isolated database and its isolated temporary upload directory. Its fixture authentication and simulated OCR exist only in the test executable.

## Live acceptance

After configuring the endpoint/key and applying migrations, use a clear card that was not in the training set. Report it as a Student with a different nine-digit reporter number, then verify all four extracted values and the real image as Admin. Verify the student sees the image privacy placeholder plus the owner name, major, and faculty, but no card-owner university number or protected image URL. Repeat with a card matching the reporter number and confirm rejection. Test replacement and delivery. Automated simulated responses do not establish live OCR accuracy or validate the external model's endpoint, credentials, or WebP acceptance.

## File inventory

Created (paths relative to the repository root):

- `UniSphere/Controllers/LostAndFoundController.cs`
- `UniSphere/Areas/Admin/Controllers/LostAndFoundController.cs`
- `UniSphere/Models/LostAndFound/LostAndFoundItem.cs` (also defines SecurityOffice and status)
- `UniSphere/ViewModels/LostAndFound/LostAndFoundViewModels.cs`
- `UniSphere/Services/LostAndFound/UniversityCardReader.cs`
- `UniSphere/Services/LostAndFound/LostAndFoundImageStorage.cs`
- `UniSphere/Services/LostAndFound/LostAndFoundWorkflow.cs`
- `UniSphere/Data/LostAndFoundModelConfiguration.cs`
- `UniSphere/Data/Migrations/20260912113924_RestoreLostAndFound.cs` and its `.Designer.cs`
- `UniSphere/Views/LostAndFound/Form.cshtml`, `Index.cshtml`, and `Details.cshtml`
- `UniSphere/Areas/Admin/Views/LostAndFound/Index.cshtml`, `Details.cshtml`, and `Setup.cshtml`
- `UniSphere/wwwroot/js/lost-and-found.js`
- `tests/UniSphere.LostAndFoundChecks/UniSphere.LostAndFoundChecks.csproj`, `Program.cs`, and `ProviderChecks.cs`
- `docs/lost-and-found.md`

Modified:

- `UniSphere/Program.cs`: service registration and private-image cookie denial responses.
- `UniSphere/Data/ApplicationDbContext.cs` and its migration snapshot: module entities only.
- `UniSphere/Controllers/HomeController.cs`: legacy LostFound route redirects to the module.
- `UniSphere/Views/Home/Index.cshtml` and `LostFound.cshtml`: activate LostAndFound.
- `UniSphere/Views/Shared/_Layout.cshtml`: activate only the LostAndFound header/footer links and remove their Coming Soon badges.
- `UniSphere/Areas/Admin/Views/Dashboard/Index.cshtml`: management link.
- `UniSphere.sln`: include the dedicated test executable.
- `.gitignore`: exclude module uploads.

No existing Campus or Transportation implementation, Identity user fields, prior migrations, or account forms were changed.

## Verification recorded on 2026-09-12

- Full solution build: passed, zero warnings and errors.
- LostAndFound HTTP/SQL/storage/provider checks: 177 passed.
- Existing Campus checks: 77 passed (non-database suite).
- Existing Razor UI checks: 57 passed.
- EF `has-pending-model-changes`: no pending changes.
- `git diff --check`: passed.

The new migration was applied and tested in isolated temporary databases, which were removed by the runner. It was not applied to the application's existing database. Azure live extraction remains unverified until endpoint/key configuration and a real-card acceptance test are completed. No commits or pushes were made.

## Subsequent LostAndFound UI update

The required Yes/No question is first in Create, with no initial choice. The existing server reader verifies all four fields before persisting the report or image; invalid/unreadable cards return a clear validation error. The accessible native file input has a styled upload area and a live selected-filename label. Valid submission shows processing text and a spinner and blocks repeat submission. Invalid forms remain editable, and back navigation resets the loading state.

Student and Admin lists use matching responsive Bootstrap cards with actions. Student list/details now display owner name, major, and faculty, while continuing to omit the owner number and protected image URL. Admin cards show all owner fields and the authorized image route. This UI update changes no schema, migration, ownership, or image-access authorization rules.

Validation: full Release solution build passed with zero warnings/errors; 205 LostAndFound HTTP/SQL/provider checks, 57 existing Razor UI checks, and 20 headless Chrome interaction checks passed. Release was used because an existing running application locked the Debug executable. Live Azure accuracy was not retested; automated provider responses exercise acceptance and rejection behavior.

Files changed for this UI update only:

- `UniSphere/Controllers/LostAndFoundController.cs`
- `UniSphere/ViewModels/LostAndFound/LostAndFoundViewModels.cs`
- `UniSphere/Services/LostAndFound/UniversityCardReader.cs` (validation message)
- `UniSphere/Views/LostAndFound/Form.cshtml`, `Index.cshtml`, `Details.cshtml`
- `UniSphere/Areas/Admin/Views/LostAndFound/Index.cshtml`, `Details.cshtml`
- `UniSphere/wwwroot/js/lost-and-found.js`
- `UniSphere/wwwroot/css/lost-and-found.css` (new, module-scoped)
- `tests/UniSphere.LostAndFoundChecks/Program.cs`
- `tests/UniSphere.LostAndFoundChecks/BrowserChecks.js` (new)
- `docs/lost-and-found.md`

The HTTP suite exports the real Create form with local CSS/JS to `artifacts/lost-and-found-ui/create.html`. Open it in a browser to run the interaction checks. The page uses synthetic inputs and does not submit real reports. Results appear at the bottom of the page; `data-browser-checks="passed"` on the root element confirms success. Generated HTML and browser outputs are ignored by Git.
