# UniSphere — Software Engineering Audit

**Audit date:** 2026-11-05 (Asia/Amman)

**Reviewed revision:** `64a0dd028930cd8f0a4f9625e26160936f41ea7a`

**Branch:** `dev/aboNaeem`

**Scope:** Repository engineering review, safe local validation, and dependency advisory lookup. Audit only.

## 1. Executive Summary

**UniSphere demonstrates good software engineering in several important areas, but the practices are not yet consistent enough to call it production-ready. Its engineering quality score is 74/100.** This is an evidence-weighted review judgment, not a certification, benchmark, or measured coverage percentage.

The application is a pragmatic ASP.NET Core MVC monolith with feature-focused services. Particularly strong work appears in role-based authorization, purpose-bound email OTPs, transaction/concurrency safeguards, private card-image handling, deferred image cleanup, and camera processing in a worker. These mechanisms go substantially beyond making a demonstration run.

The most immediate weaknesses concern repeatable verification and release readiness. Two existing JavaScript test fixtures fail against current code; `dotnet test` executes no discovered test suite; the Microsoft authentication check project is outside the solution; and no CI workflow is tracked. Debug builds succeed, but Release is blocked in this environment by the ImageSharp license build requirement. Some MVC actions still own substantial workflow orchestration, and frontend styles retain overlapping legacy layers.

No P0 issue or confirmed student-to-administrator authorization bypass was found. That statement is limited to the inspected source and executed checks: production hosting, actual cloud permissions, a full role-by-route HTTP matrix, and database-backed integration suites were not validated during this audit. Database suites were deliberately not executed because they create/migrate/write databases, which the audit instructions prohibit.

**Five highest-value improvements before graduation:**

1. Repair the two stale test fixtures and introduce one explicit verification command and CI gate that includes all four check projects and relevant browser checks.
2. Make a clean Release build reproducible with the required ImageSharp license configuration, documented deployment prerequisites, and a protected CI secret source.
3. Strengthen account assurance: longer passwords, an implemented admin MFA flow, and a clear distinction between mailbox verification and verified university membership.
4. Validate and document the intended hosting topology: trusted proxy handling, rate-limit behavior, shared authentication keys when needed, and private blob permissions.
5. Extract maintenance submission orchestration into a focused service and standardize campus dependencies through DI, preserving current transaction and compensation behavior with focused tests.

## 2. Repository Overview

### Inventory and methodology

The initial `git status --porcelain=v1` output was empty. The repository contained **557 tracked files**, including **17 controller files, 39 service files, 11 model files, 80 Razor files, 33 application JavaScript files, 22 application CSS files, and 23 migration classes** excluding migration designers. These are file counts, not counts of types or features. Generated/vendor code was inventoried; the detailed review concentrated on application boundaries, security-sensitive flows, persistence, browser lifecycle, and executable checks rather than treating every vendor line as original engineering.

| Layer / feature | Actual implementation and evidence |
| --- | --- |
| Solution | One .NET 8 MVC application and three check projects in [`UniSphere.sln:6`](../../UniSphere.sln#L6). A fourth, [`UniSphere.MicrosoftAuthChecks.csproj:1`](../../tests/UniSphere.MicrosoftAuthChecks/UniSphere.MicrosoftAuthChecks.csproj#L1), exists outside the solution. |
| HTTP/UI | Public and signed-in controllers, an Admin area, Razor views, view models, localized resources, shared layout/partials. [`RoleNames.cs:3`](../../UniSphere/Constants/RoleNames.cs#L3) defines actual administrative responsibilities. |
| Services/interfaces | Campus directory, graph/path/routing, Lost & Found workflow, email, OCR, image/blob storage, maintenance helpers, and cleanup workers. Interfaces are concentrated at replaceable external boundaries such as [`IBlobStorageService.cs:6`](../../UniSphere/Services/Storage/IBlobStorageService.cs#L6) and [`UniversityCardReader.cs:21`](../../UniSphere/Services/LostAndFound/UniversityCardReader.cs#L21). No separate generic repository layer is present. |
| Composition | [`Program.cs:18`](../../UniSphere/Program.cs#L18) registers SQL Server DbContext; Identity and email follow; [`Program.cs:73`](../../UniSphere/Program.cs#L73) registers provider/storage/workflow services and hosted cleanup workers. |
| Persistence | [`ApplicationDbContext.cs:8`](../../UniSphere/Data/ApplicationDbContext.cs#L8) extends IdentityDbContext and exposes 17 application DbSets. `CampusEntranceSection` is also mapped through relationships without its own DbSet. Feature-specific model configuration and a migration snapshot are present. |
| Navigation | Campus graph routing, entrance/room handling, manual/GPS origin, Leaflet markers, and optional speech guidance. [`CampusRoutingService.cs:37`](../../UniSphere/Services/CampusRoutingService.cs#L37) loads graph data and computes routes. The outdoor fallback is explicitly an estimate, not a road-network navigation service: [`OutdoorRoutingService.cs:10`](../../UniSphere/Services/OutdoorRoutingService.cs#L10). |
| Lost & Found/cards | Ownership-aware reports, restricted card images, OCR review workflow, security-office administration/navigation, and delivery status. OCR integration exists; successful live Azure operation was not established by this audit. |
| Additional functionality | Maintenance reporting, photos, notes, history, notifications, and role-specific administration are implemented. Optional university Microsoft OIDC is implemented behind configuration: [`MicrosoftUniversityAuthentication.cs:18`](../../UniSphere/Services/MicrosoftUniversityAuthentication.cs#L18). |
| Browser code | Plain JavaScript modules/IIFEs and shared window APIs, Bootstrap, Leaflet, locally bundled OpenCV, and a dedicated card-processing worker. No npm build pipeline or frontend dependency lockfile was found in the tracked inventory. |
| Configuration | `appsettings.json`, `appsettings.Development.json`, launch profiles, user-secrets integration, environment-based configuration, and a local EF tool manifest. No tracked production-specific deployment configuration or CI workflow was found. Secret values were neither printed nor reproduced. |
| Documentation/workflow | README, module reports, historical audits, ERDs and screenshots. README explains console-check execution and warns about database modes: [`README.md:94`](../../README.md#L94). Remote branch protections and deployment settings were not inspected. |

The dependency scan and source references reflect this revision. Historical reports are context, not proof that their old test counts or deployment claims remain true. No definitely orphaned application JS/CSS asset was established by reference inspection. Legacy `Admin` remains deliberately defined but grants no administrative access by itself; this is documented compatibility code, not proof of an active obsolete feature.

## 3. Engineering Scorecard

Scores account for implementation quality and the ability to verify and operate it. Unexecuted infrastructure-dependent tests are limitations, not failed tests.

| Category | Score | Strengths and deductions | Confidence / limitations |
| --- | ---: | --- | --- |
| Architecture & SOLID | **16/20** | Useful feature services and external interfaces; suitable monolith size. Deduct for hidden/manual campus dependencies and controller-owned maintenance orchestration. [`Program.cs:73`](../../UniSphere/Program.cs#L73), [`CampusController.cs:55`](../../UniSphere/Controllers/CampusController.cs#L55), [`MaintenanceController.cs:95`](../../UniSphere/Controllers/MaintenanceController.cs#L95). | High for source structure; medium for future change cost. No rewrite is warranted. |
| Code Quality & Maintainability | **11/15** | Async, nullable context, explicit validation and bounded provider handling are widespread. Dense multi-responsibility actions, inconsistent cancellation, repeated service resolution, and legacy CSS raise change cost. [`UniSphere.csproj:5`](../../UniSphere/UniSphere.csproj#L5), [`UsersController.cs:17`](../../UniSphere/Areas/Admin/Controllers/UsersController.cs#L17), [`LostAndFoundWorkflow.cs:168`](../../UniSphere/Services/LostAndFound/LostAndFoundWorkflow.cs#L168). | Medium-high; no exhaustive static-analyzer or duplication measurement. |
| Security | **16/20** | Role boundaries, CSRF, ownership filters, OTP purpose/lifetime/replay controls and safe image/provider boundaries are substantive. Six-character passwords, absent complete admin MFA flow, and hosting-dependent controls remain concerns. [`AccountController.cs:70`](../../UniSphere/Controllers/AccountController.cs#L70), [`StudentAuthEmailService.cs:85`](../../UniSphere/Services/Email/StudentAuthEmailService.cs#L85), [`LostAndFoundController.cs:20`](../../UniSphere/Controllers/LostAndFoundController.cs#L20). | Medium-high for code; medium overall because production configuration and full authenticated HTTP matrix are unverified. |
| Database Engineering | **8/10** | Constraints, restrictive FKs, row versions, idempotency keys, transaction-owned locks and durable cleanup intent. Some invariants remain service-enforced and cleanup query indexes merit review. [`CampusPathConfiguration.cs:23`](../../UniSphere/Data/CampusPathConfiguration.cs#L23), [`MaintenanceModelConfiguration.cs:14`](../../UniSphere/Data/MaintenanceModelConfiguration.cs#L14), [`ImageCleanup.cs:19`](../../UniSphere/Services/LostAndFound/ImageCleanup.cs#L19). | Medium; migration execution, actual schema drift and query plans not checked. |
| Testing & Reliability | **9/15** | Substantial scenario checks and real browser fixtures; safe suites pass. Two stale fixtures fail, ordinary `dotnet test` provides no execution signal, one project is omitted from the solution, and no tracked CI gate exists. [`CampusChecks.csproj:3`](../../tests/UniSphere.CampusChecks/UniSphere.CampusChecks.csproj#L3), [`platform-client-checks.cjs:18`](../../tests/UniSphere.CampusChecks/platform-client-checks.cjs#L18), [`campus-marker-icons.test.cjs:18`](../../tests/UniSphere.CampusChecks/campus-marker-icons.test.cjs#L18). | High for executed results; medium for database-backed reliability. No coverage percentage measured. |
| Performance & Scalability | **7/10** | No-tracking/projections, upload concurrency limits, worker processing and bounded cleanup. Catalog/graph materialization, per-request identity validation and synchronous cleanup need workload measurements. [`RequestProtection.cs:38`](../../UniSphere/Services/RequestProtection.cs#L38), [`CampusDirectory.cs:138`](../../UniSphere/Services/CampusDirectory.cs#L138), [`Program.cs:45`](../../UniSphere/Program.cs#L45). | Medium-low for performance magnitude; no benchmark, production load or query-plan evidence. |
| Frontend Engineering | **4/5** | Bilingual/RTL layout, accessible controls, camera cleanup, worker disposal and reduced-motion handling. Shared style layering and fragile hand-written DOM mocks remain debt. [`_Layout.cshtml:4`](../../UniSphere/Views/Shared/_Layout.cshtml#L4), [`lost-found-camera.js:19`](../../UniSphere/wwwroot/js/lost-found-camera.js#L19), [`site.css:791`](../../UniSphere/wwwroot/css/site.css#L791). | Medium; selected Chrome fixtures passed, not full browser/device/a11y certification. |
| Documentation & Workflow | **3/5** | Useful setup/validation warnings and extensive module documentation. No CI, no tracked SDK pin, incomplete solution membership and a locally blocked Release build weaken reproducibility. [`README.md:63`](../../README.md#L63), [`README.md:105`](../../README.md#L105), [`UniSphere.sln:6`](../../UniSphere.sln#L6). | High for repository evidence; remote policies and production runbooks may exist elsewhere. |
| **TOTAL** | **74/100** | **Sound engineering foundations with important verification, deployment and consistency gaps.** | **Overall confidence: medium-high for repository findings, medium for operational readiness.** |

## 4. Architecture Analysis

The appropriate description is a **feature-oriented MVC monolith**, not Clean Architecture. Controllers, services, models and persistence share one application assembly; several controllers depend directly on EF Core. That is a reasonable choice for this project's scale. Adding repository wrappers or splitting assemblies solely to match a diagram would add little value.

Separation is strongest around external I/O and difficult workflows. The Lost & Found workflow owns upload association, duplicate-card locking, optimistic concurrency and cleanup intent. OCR, email and blob services expose replaceable boundaries, which the provider tests use effectively. Scoped DbContext-dependent services and singleton provider clients/limiter helpers generally have appropriate lifetimes. Hosted workers acquire scopes rather than capturing a request DbContext. See [`LostAndFoundWorkflow.cs:110`](../../UniSphere/Services/LostAndFound/LostAndFoundWorkflow.cs#L110), [`ImageCleanup.cs:73`](../../UniSphere/Services/LostAndFound/ImageCleanup.cs#L73), and [`Program.cs:73`](../../UniSphere/Program.cs#L73).

The main inconsistency is workflow ownership. Maintenance creation still performs policy checks, image preparation/upload, idempotency handling, persistence, compensation and HTTP error mapping inside one MVC action. Campus actions sometimes use constructor/action DI, sometimes `RequestServices`, and sometimes `new CampusDirectory(context)` despite registration. These are concrete testability and dependency-visibility issues (SE-05), not evidence that every controller is a “God Class.” The largest reviewed controller is 293 lines; size alone does not justify a rewrite.

SOLID assessment: SRP is partially applied; dependency inversion is useful at provider boundaries but inconsistent internally; interface sizes are generally focused. No circular DI dependency or specific Liskov-substitution violation was established. Pure static helpers for formatting, geometry and normalization are reasonable. Static helpers become less convenient where they conceal service lookup or time dependencies, but no blanket conversion to interfaces is recommended. Razor primarily handles rendering/presentation; no confirmed database-writing business workflow was found in a view.

## 5. Code Quality Findings

The code uses async database/provider APIs, nullable reference types, explicit view models and input bounds. Inspected runtime paths did not reveal a concrete `.Result`/`.Wait()` sync-over-async defect. Provider calls dispose requests/responses, use cancellation/timeout controls and classify safe errors; SMTP and OCR tests validate those behaviors.

The maintainability issues are narrower and actionable:

- **Workflow/dependency consistency (SE-05):** extract the maintenance use case and inject campus collaborators explicitly. Keep HTTP results and view construction in MVC.
- **Cancellation/diagnostics (SE-06):** newer modules propagate cancellation, while user/admin actions omit tokens. Lost & Found catches cancellation alongside persistence errors, then may drain cleanup with `CancellationToken.None`. Compensation is necessary, but the durable queue already supports deferral; bounded cleanup and explicit cancellation semantics would be clearer.
- **Layered CSS (SE-09):** shared, legacy and newer token rules overlap. Consolidation should be driven by computed styles and regression checks, not bulk removal.

Logging is better at provider boundaries than across business failures. OCR emits structured phase/duration/correlation information while avoiding card data; maintenance emits safe failure types. Some errors are collapsed into a generic conflict without a corresponding structured operation log, such as [`LostAndFoundWorkflow.cs:168`](../../UniSphere/Services/LostAndFound/LostAndFoundWorkflow.cs#L168). Request/MVC log filters intentionally reduce credential leakage (`Program.cs:10`); operational visibility should be restored through safe, explicit events and metrics rather than enabling sensitive request logging indiscriminately.

## 6. Security Findings

### Confirmed controls

| Threat area | Evidence and result |
| --- | --- |
| Student/admin separation | Admin controllers use explicit role attributes; user management requires SuperAdmin. `CampusPathsController` protects mutations while deliberately allowing public graph reads. [`UsersController.cs:13`](../../UniSphere/Areas/Admin/Controllers/UsersController.cs#L13), [`CampusPathsController.cs:10`](../../UniSphere/Controllers/CampusPathsController.cs#L10), [`RoleNames.cs:6`](../../UniSphere/Constants/RoleNames.cs#L6). Registration assigns only Student (`AccountController.cs:60`). A student role does not satisfy these backend policies, regardless of URL or hidden UI. |
| Authorization test evidence | Existing policy checks explicitly deny Student access to Campus Admin: [`CampusChecks/Program.cs:123`](../../tests/UniSphere.CampusChecks/Program.cs#L123). Existing HTTP tests deny maintenance-only admins access to unrelated admin areas: [`MaintenanceAdminChecks.cs:50`](../../tests/UniSphere.CampusChecks/MaintenanceAdminChecks.cs#L50). Those DB-backed suites were inspected, not rerun. The executed request-protection suite independently confirmed anonymous upload rejection before processing. |
| Ownership / IDOR | Lost & Found edits/deletes resolve through `OwnItems()` constrained by the current user ID; public student image access excludes university cards. [`LostAndFoundController.cs:20`](../../UniSphere/Controllers/LostAndFoundController.cs#L20), [`LostAndFoundController.cs:77`](../../UniSphere/Controllers/LostAndFoundController.cs#L77), [`LostAndFoundController.cs:128`](../../UniSphere/Controllers/LostAndFoundController.cs#L128). No bypass was established in inspected paths. |
| CSRF | Mutation actions use explicit antiforgery or controller-wide automatic validation. Logout is POST. Culture changes validate antiforgery and local return URLs; executed rendering/HTTP fixture checks cover this. [`AccountController.cs:132`](../../UniSphere/Controllers/AccountController.cs#L132), [`CultureController.cs:8`](../../UniSphere/Controllers/CultureController.cs#L8). |
| OTP and recovery | Separate purposes, salted password-hasher storage of bound codes, 10-minute expiry, five failed attempts, delivery acceptance state, transaction locking, random reset grants and fixed-time hash comparison. Reset grant is consumed transactionally. [`StudentAuthEmailService.cs:27`](../../UniSphere/Services/Email/StudentAuthEmailService.cs#L27), [`StudentAuthEmailService.cs:101`](../../UniSphere/Services/Email/StudentAuthEmailService.cs#L101), [`StudentAuthEmailService.cs:140`](../../UniSphere/Services/Email/StudentAuthEmailService.cs#L140). Email verification is not treated as an unrestricted reset token. |
| Login/session | Failed passwords are counted explicitly; successful sign-in still uses Identity. Cookie validation checks security stamp and student confirmation. The 14-day sliding lifetime is an explicit tradeoff, not evidence of credential storage. [`AccountController.cs:83`](../../UniSphere/Controllers/AccountController.cs#L83), [`StudentAuthentication.cs:15`](../../UniSphere/Services/StudentAuthentication.cs#L15), [`AuthenticationSessionPolicy.cs:7`](../../UniSphere/Services/AuthenticationSessionPolicy.cs#L7). |
| Images and paths | Image content/size/dimensions are validated and decoded/re-encoded; generated storage keys and restricted read paths reduce upload/path risks. Card images are private and returned through role-protected actions with restrictive caching. [`LostAndFoundImageStorage.cs:27`](../../UniSphere/Services/LostAndFound/LostAndFoundImageStorage.cs#L27), [`LostAndFoundImageResponse.cs:8`](../../UniSphere/Services/LostAndFound/LostAndFoundImageResponse.cs#L8). |
| SQL / XSS | Reviewed variable SQL uses EF interpolation, including card locks and image reservations; fixed raw SQL is not user concatenation. Razor output encoding and default JSON serialization are used for inline JSON; map content commonly uses text nodes. `Html.Raw(JsonSerializer.Serialize(...))` was not treated as an XSS finding without an unsafe encoder/input path. [`LostAndFoundWorkflow.cs:119`](../../UniSphere/Services/LostAndFound/LostAndFoundWorkflow.cs#L119), [`_Layout.cshtml:168`](../../UniSphere/Views/Shared/_Layout.cshtml#L168). |
| Provider/cloud boundaries | OCR validates operation locations and disables automatic redirects; fake-provider checks confirm the key is not sent to a foreign operation URL. Blob access uses DefaultAzureCredential. These are code controls; actual container ACL/RBAC was not inspected. [`Program.cs:74`](../../UniSphere/Program.cs#L74), [`UniversityCardReader.cs:70`](../../UniSphere/Services/LostAndFound/UniversityCardReader.cs#L70), [`BlobStorageService.cs:8`](../../UniSphere/Services/Storage/BlobStorageService.cs#L8). |
| Optional Microsoft sign-in | Tenant/identity validation, no automatic email-based account linking, transactionally created users, and rejection of privileged existing accounts are implemented. [`MicrosoftUniversityAuthentication.cs:127`](../../UniSphere/Services/MicrosoftUniversityAuthentication.cs#L127). Live tenant configuration and login were not tested. |

### Remaining concerns and boundaries

**Password policy and admin MFA (SE-03):** the configured minimum is six characters. Only the non-alphanumeric requirement is explicitly relaxed; digit, uppercase and lowercase defaults remain in effect. It would be incorrect to report those requirements as absent. The local login path does not implement a complete MFA challenge/enrollment flow; a `RequiresTwoFactor` result falls through to a generic failure. Raising a flag in the database would not by itself implement MFA. Stronger length and usable privileged MFA are recommended in line with [OWASP authentication guidance](https://cheatsheetseries.owasp.org/cheatsheets/Authentication_Cheat_Sheet.html) and the [Identity configuration documentation](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-8.0).

**Identity assurance (SE-10):** registration accepts a separate, syntactically valid email and a user-selected numeric StudentId. Email OTP proves that mailbox, not ownership of the StudentId or enrollment. The test explicitly uses a non-university mailbox (`RegistrationAuditChecks.cs:37`). This may match the desired open-registration policy, but the product must not present it as university identity verification. The unique StudentId also permits reservation by the first registrant. No administrative escalation follows from this observation.

**Hosting topology (SE-04):** process-local quotas are real and tested. Known-user OTP issuance additionally has a database-backed resend interval; it is not wholly bypassed by switching instances. Login/email IP limits and unknown-ID cooldown remain instance-local. Trusted forwarding/key persistence may be supplied by IIS/Azure/platform configuration, so absence from Program.cs is a deployment verification gap, not proof production is misconfigured.

No secret was reproduced. Current tracked configuration and relevant source were reviewed, not a forensic scan of all historical Git blobs or external secret stores. No confirmed SQL injection, exploitable XSS, arbitrary file-read/write, or privilege escalation was established. Global CSP and explicit browser-hardening policy remain an optional follow-up (SE-12); upstream headers and antiforgery defaults can already provide some protections.

## 7. Database Findings

The schema is more deliberate than a collection of unconstrained tables:

- Campus coordinates and edge ordering/distance are constrained; duplicate undirected graph edges are prevented. Building codes/reference keys and child seed identities have uniqueness constraints. [`CampusModelConfiguration.cs:13`](../../UniSphere/Data/CampusModelConfiguration.cs#L13), [`CampusPathConfiguration.cs:31`](../../UniSphere/Data/CampusPathConfiguration.cs#L31).
- StudentId is filtered-unique, OTP purpose is unique per user, and OTP concurrency uses rowversion. [`ApplicationDbContext.cs:38`](../../UniSphere/Data/ApplicationDbContext.cs#L38).
- Maintenance includes listing indexes, per-reporter submission idempotency, note request uniqueness, unique photo keys and status consistency checks. [`MaintenanceModelConfiguration.cs:14`](../../UniSphere/Data/MaintenanceModelConfiguration.cs#L14).
- Lost & Found and maintenance use restrictive foreign keys where deleting identities/offices/history would be damaging. OTP cleanup cascades with its user; entrance sections cascade with entrances; graph-node relationships restrict deletion. These are intentional differences, not inconsistent conventions by themselves.
- Card writes serialize on a SQL application lock, recheck duplication, associate reserved uploads under locks, and use rowversion on edits. Durable image cleanup handles upload/association/deletion races. This is a strong implementation detail, though complex enough to require maintained integration tests.

Two improvement areas are SE-07 and SE-08: catalog reads scale with the active catalog, and cleanup filters/reference checks lack targeted indexes. Card-number uniqueness currently relies on the workflow lock and a nonunique database index. A filtered unique index could be defense in depth after validating historical rows, but this audit found no normal workflow race producing duplicates. Any future constraint must preserve the current **all-status** rule: delivered cards are also treated as duplicates by [`DuplicateCardChecks.cs:53`](../../tests/UniSphere.LostAndFoundChecks/DuplicateCardChecks.cs#L53).

Migrations are explicitly applied by operators; production startup calls seeding, not `Migrate`. [`README.md:69`](../../README.md#L69), [`Program.cs:144`](../../UniSphere/Program.cs#L144), [`DbInitializer.cs:9`](../../UniSphere/Data/DbInitializer.cs#L9). Migration/source inspection found coherent configuration, but no claim is made that the deployed database matches the snapshot. The existing pending-model/migration checks were not executed because their harness applies migrations. Startup campus seeding is serialized and records exclusions; role bootstrap has a smaller check-then-create race on simultaneous first deployment (SE-11).

## 8. Frontend Findings

The frontend has meaningful lifecycle and accessibility engineering. The layout emits `lang`/`dir`, a skip link and a main landmark. Camera controls use a named native dialog and status text. Camera code stops media tracks, revokes preview object URLs and handles hidden/pagehide transitions; OpenCV runs in a worker and releases matrices in `finally`. [`_Layout.cshtml:4`](../../UniSphere/Views/Shared/_Layout.cshtml#L4), [`_CameraCapture.cshtml:1`](../../UniSphere/Views/LostAndFound/_CameraCapture.cshtml#L1), [`lost-found-camera.js:19`](../../UniSphere/wwwroot/js/lost-found-camera.js#L19), [`card-processor-worker.js:13`](../../UniSphere/wwwroot/js/card-processor-worker.js#L13).

The document-processing check exercised a synthetic perspective image through the shipped OpenCV code and passed nine assertions. This proves useful algorithm/lifecycle paths, not recognition accuracy on real university cards. OTP rendering/validation passed in actual Chrome fixtures for both languages. Speech tests passed at 1440px and 390px with mocked speech boundaries; installed Arabic voices and mobile audio behavior remain device-dependent.

The main frontend finding is CSS ownership (SE-09). Multiple broad stylesheets load globally, and a legacy tail in site.css overlaps newer theme rules. No measured render regression or definite dark-theme contrast failure is asserted. Every application JS/CSS asset had a reference in the inspected source; no asset was recommended for deletion merely because it looked old. Root-relative worker URLs would require attention for a virtual-directory deployment, but this was not elevated to a defect without a requirement to support that deployment mode.

Full visual regression, keyboard-only completion, screen-reader behavior, actual touch gestures, Safari/iOS, real camera permissions/orientation and measured color contrast were not tested. Passing source checks or an emulated viewport does not certify WCAG conformance or physical-device compatibility.

## 9. Testing Results

### Executed during this audit

Environment: Windows PowerShell; .NET SDK **9.0.318** targeting .NET 8; Node **v24.22.1**; installed Chrome for the selected headless fixtures. No dependencies or skills were installed. Existing restored assets were used with `--no-restore` for builds/runs.

| Command / check | Result | What it establishes |
| --- | --- | --- |
| `dotnet build UniSphere.sln --no-restore --nologo -v:minimal` | **PASS**, 0 errors, 1 license warning | Debug compilation of application and the three solution check projects. |
| `dotnet build tests/UniSphere.MicrosoftAuthChecks/UniSphere.MicrosoftAuthChecks.csproj --no-restore --nologo -v:minimal` | **PASS**, same license warning | The omitted fourth project also compiles independently. |
| `dotnet build UniSphere.sln --no-restore --nologo -c Release -v:minimal` | **BLOCKED — license prerequisite**, command exit 1 | ImageSharp build target reports no Six Labors license. Not a demonstrated C# compilation defect or a legal determination. |
| `dotnet test UniSphere.sln --no-build --no-restore --nologo` | Exit 0, **no discovered/executed test suite output** | Not evidence that application checks ran. These projects are executable harnesses, not a conventional test SDK suite. |
| `dotnet run --no-build --no-restore --project tests/UniSphere.CampusChecks -- --ui-render` | **545 passed** | Compiled Razor/sample-role rendering plus isolated culture/antiforgery behavior. Not controller/database integration coverage. |
| Same CampusChecks command with `--request-protection` | **60 passed** | Local isolated HTTP limits, policy metadata, anonymous upload denial, concurrency budgets and localized 429 behavior; no application database/provider. |
| Same CampusChecks command with `--smtp` | **17 passed** | Fake/intercepted SMTP configuration, cancellation, timeout and safe logging; no real mail sent. |
| `dotnet run --no-build --no-restore --project tests/UniSphere.LostAndFoundChecks -- --provider-checks-only` | **33 passed** | Fake HTTP OCR provider, failure classifications, operation-location safety and safe diagnostics. |
| `node tests/UniSphere.LostAndFoundChecks/document-processing-checks.cjs` | **9 passed** | Synthetic detection/perspective processing through bundled OpenCV 4.13.0. |
| `node tests/UniSphere.CampusChecks/voice-checks.cjs` | **58 passed** | Language, routing instruction and mocked speech state checks. |
| `node tests/UniSphere.CampusChecks/preferences-checks.cjs` | **24 passed** | Clock boundaries, persistence, blocked storage and accessible theme state. |
| `node tests/UniSphere.CampusChecks/otp-browser-checks.cjs` | **48 passed** | Real DOM/jQuery validation in English/Arabic fixtures; backend requests blocked. |
| `node tests/UniSphere.CampusChecks/voice-browser-checks.cjs` | **PASS at 1440px and 390px** | Real DOM with mocked speech boundary. |
| `node tests/UniSphere.CampusChecks/platform-client-checks.cjs` | **FAIL — stale fixture**, after 16 theme assertions | Document mock lacks `addEventListener`; password code now uses delegation. |
| `node tests/UniSphere.CampusChecks/campus-marker-icons.test.cjs` | **FAIL — stale fixture** | Mock input lacks `parentElement`; current finder hides the containing room field group. |
| `node --check` for all application JS files | **33 files passed** | Syntax only. |
| `dotnet list UniSphere.sln package --vulnerable --include-transitive --source https://api.nuget.org/v3/index.json` and equivalent fourth-project command | **No known vulnerable packages reported for all five projects** | Advisory result from the current NuGet source; not proof of no vulnerabilities, and not a scan of vendored JS/CSS/native/browser/runtime assets. |

An initial package-list invocation with `--no-restore` was unsupported by the installed SDK. It was corrected to the supported read-only package-list command above. No restore/install was performed. Build artifacts were generated in ignored bin/obj paths; Razor fixtures and browser profiles were generated in temporary locations. These are validation artifacts, not application-source edits.

### Failure diagnosis and blocked coverage

Both JavaScript failures are fixture incompatibilities, not demonstrated app defects. The delegated password implementation is at [`account-password.js:2`](../../UniSphere/wwwroot/js/account-password.js#L2); the old mock is at [`platform-client-checks.cjs:22`](../../tests/UniSphere.CampusChecks/platform-client-checks.cjs#L22). The marker fixture lacks parent relationships at [`campus-marker-icons.test.cjs:18`](../../tests/UniSphere.CampusChecks/campus-marker-icons.test.cjs#L18), while [`campus-finder.js:126`](../../UniSphere/wwwroot/js/campus-finder.js#L126) accesses the room input's actual wrapper present in [`Map.cshtml:16`](../../UniSphere/Views/Campus/Map.cshtml#L16). They still represent broken regression protection and must not be reported as passing.

The full Campus, CampusPath, LostAndFound and MicrosoftAuth integration modes were **blocked by audit scope**, not failed or assumed unavailable. They create fixtures, run migrations, or write configured/disposable databases. For example, [`MicrosoftAuthChecks/Program.cs:105`](../../tests/UniSphere.MicrosoftAuthChecks/Program.cs#L105) explicitly migrates its test database; [`CampusPathChecks/Program.cs:25`](../../tests/UniSphere.CampusPathChecks/Program.cs#L25) selects isolated versus configured data. The application entry point was not launched because it performs startup seeding. Camera/map browser suites that depend on freshly exported DB-backed fixtures or a running application were not counted as executed; older artifacts were not accepted as current evidence.

Critical next scenarios: an explicit anonymous/Student/each-admin HTTP route matrix; stale-cookie behavior after demotion/deactivation; simultaneous OTP verification/reset consumption; simultaneous report/photo cleanup and save; idempotent duplicate maintenance submissions; graph edits during route calculation; provider interruption after upload; real-camera cancel/reopen/orientation on mobile. Existing suites cover parts of this list, especially concurrency and maintenance permissions, but a reliable execution gate must demonstrate them together. No coverage percentage was measured.

## 10. Performance Analysis

| Observation | Classification | Recommended validation |
| --- | --- | --- |
| Directory suggestions materialize the active identity/code catalog before grouping/paging; searches add a match query and presentation query (`CampusDirectory.cs:138–159`). | **Confirmed work pattern**, not measured slowness. Small campus catalogs may make this acceptable. | Query count/returned rows and p95 latency with a larger synthetic catalog; consider projection/grouping changes or a versioned cache only if justified. |
| Routing loads active graph nodes/edges, uses a serializable read transaction, and computes paths with a priority queue (`CampusRoutingService.cs:62–69,186`). | **Confirmed design**; large graphs/concurrent edits may increase CPU or lock contention. | Representative node/edge counts, concurrent route/edit workload, lock waits; do not replace the algorithm without evidence. |
| Security-stamp validation interval is zero and custom cookie validation performs another user lookup (`Program.cs:45`, `StudentAuthentication.cs:17–21`). | **Confirmed extra identity work**, with a deliberate rapid-revocation benefit. | Measure authenticated request DB calls before considering a bounded interval or reuse of validated user data. Preserve revocation requirements. |
| Lost & Found drains up to 25 cleanup jobs on request completion with no request cancellation (`LostAndFoundWorkflow.cs:182–189`, `ImageCleanup.cs:19–20`). | **Confirmed coupling to external cleanup**; tail latency magnitude unmeasured. | Inject slow/failing storage; move normal draining to the existing worker or apply a small bounded budget while retaining durable jobs. |
| OpenCV worker processing frees native matrices; upload concurrency is limited. | **Confirmed positive controls.** | Physical mobile memory/FPS and large-but-valid input tests remain useful. |
| Several CSS bundles are globally render-blocking, including campus styles (`_Layout.cshtml:10–28`). | **Confirmed asset loading**, no transfer/paint benchmark. | Per-page network/CSS coverage and computed-style checks before splitting. |

There are no invented throughput numbers, latency improvements, memory measurements or scalability claims. The code is plausible for a university project workload; multi-instance operation and large-data behavior remain unproven.

## 11. Vibe Coding Warning Signs

The warning signs concern consistency and change discipline, not the origin of the code:

- Tests drifted after DOM behavior changed, leaving two runnable checks broken (SE-01).
- Legacy CSS overrides coexist with newer token layers, making local edits affect distant pages (SE-09).
- Service extraction is uneven: Lost & Found has a workflow service, while maintenance orchestration remains in its controller; campus dependencies use multiple patterns (SE-05).
- Build/test success can be overstated if someone runs only `dotnet test` or the solution build, because the console suites and fourth project need explicit invocation (SE-01).
- Historical documentation includes prior validation claims; README correctly warns that source is authoritative, but the release process still needs one maintained source of truth (SE-02).

No evidence supports calling the entire codebase unengineered. Nor does a clean Debug build prove that patches never break unrelated features. The two stale fixtures are direct evidence of regression-gate drift; other claimed systemic breakage would require history or incident evidence that this audit did not collect.

## 12. Engineering Strengths

1. **Defense in depth for access control:** backend role attributes and ownership predicates, not just menu visibility.
2. **Purpose-aware authentication:** hashed OTPs, separate verification/reset grants, bounded attempts, expiry and transaction-controlled consumption.
3. **Real concurrency design:** rowversion, idempotency keys, SQL application locks and upload-cleanup claims address concrete races.
4. **External boundary testability:** fake SMTP/OCR transports test failure and secret-safe diagnostics without contacting providers.
5. **Private media design:** card imagery is treated differently from ordinary report images; storage keys and decoding reduce file risks.
6. **Practical browser engineering:** worker-based computer vision, media cleanup, language direction, theme persistence and reduced-motion support.
7. **Honest domain fallback:** outdoor routing is labeled an estimate; absent provider configuration has explicit behavior.
8. **Useful documentation:** setup and test modes disclose infrastructure and mutation requirements rather than claiming screenshots prove end-to-end readiness.

Evidence for these strengths is mapped in sections 4–10; their value comes from implementation and tests, not the presence of framework packages.

## 13. Prioritized Issues

**Severity:** P0 = critical security/data-integrity defect; P1 = high-priority reliability/release problem; P2 = meaningful security, maintainability, performance or testing improvement; P3 = optional hardening/limited edge case. **Effort:** S = focused change; M = coordinated code/tests/configuration work; L = broad cross-feature work. Estimates are relative, not calendar commitments.

There are **12 findings: 0 P0, 2 P1, 7 P2, 3 P3**. Conditional deployment/product concerns are labeled explicitly rather than presented as observed incidents.

### SE-01 — P1 — Regression checks are not a reliable release gate

- **Category / evidence:** Testing/workflow. Two commands fail due stale DOM mocks; test projects are executables; `dotnet test` returns success without suite execution; MicrosoftAuthChecks is absent from the solution; no `.github/workflows` files are tracked.
- **References:** [`platform-client-checks.cjs:18`](../../tests/UniSphere.CampusChecks/platform-client-checks.cjs#L18), [`campus-marker-icons.test.cjs:18`](../../tests/UniSphere.CampusChecks/campus-marker-icons.test.cjs#L18), [`CampusChecks.csproj:3`](../../tests/UniSphere.CampusChecks/UniSphere.CampusChecks.csproj#L3), [`UniSphere.sln:6`](../../UniSphere.sln#L6).
- **Root cause:** Hand-written fixtures and multiple entry points are not coordinated by a maintained automated gate.
- **Impact:** Changes can appear green while relevant checks are skipped or unusable.
- **Recommendation:** Repair mocks to model actual delegated events/parent structure, add the fourth project to the intended build inventory, and create one fail-fast validation entry point plus CI. Existing executable suites can be retained; conversion to a test framework is optional.
- **Effort / verification:** **M**. A clean environment runs all declared safe checks; deliberately failing an assertion fails the gate; isolated database suites run only against designated disposable infrastructure in the future implementation task.

### SE-02 — P1 — Release build is blocked by an undocumented environment prerequisite

- **Category / evidence:** Release reliability. Debug succeeds with a license warning; Release exits 1 because the ImageSharp build target finds no license. Configuration hooks exist, but this checkout cannot currently produce the Release artifact.
- **References:** [`UniSphere.csproj:9`](../../UniSphere/UniSphere.csproj#L9), [`UniSphere.csproj:27`](../../UniSphere/UniSphere.csproj#L27), [`README.md:63`](../../README.md#L63); exact command result in section 9.
- **Root cause:** Required release credential/configuration is not available in the audit environment and is not part of the README setup procedure.
- **Impact:** Graduation deployment or CI release can fail despite a successful Debug demonstration.
- **Recommendation:** Establish the appropriate vendor license/configuration, store it through an approved secret source, document release prerequisites and run Release in the gate. Do not commit a key or disable/bypass the vendor check.
- **Effort / verification:** **S** technically, with any external provisioning time separate. Release builds successfully in a clean authorized environment without exposing the key. This is a build-readiness finding, not a legal opinion.

### SE-03 — P2 — Password and privileged authentication assurance need strengthening

- **Category / evidence:** Security. Six-character minimum in Identity and form models; no complete administrative MFA enrollment/challenge path. OTP mailbox confirmation is not a second factor for ordinary admin login.
- **References:** [`Program.cs:24`](../../UniSphere/Program.cs#L24), [`RegisterViewModel.cs:24`](../../UniSphere/ViewModels/Account/RegisterViewModel.cs#L24), [`StudentEmailViewModel.cs:22`](../../UniSphere/ViewModels/Account/StudentEmailViewModel.cs#L22), [`AccountController.cs:99`](../../UniSphere/Controllers/AccountController.cs#L99).
- **Root cause:** Baseline password policy and a password-only local login flow remained sufficient for the initial scope.
- **Impact:** Greater exposure to weak/reused passwords, with elevated consequences for administrative accounts. Lockout and throttling mitigate but do not eliminate this risk.
- **Recommendation:** Adopt a longer passphrase-friendly minimum aligned with the chosen MFA policy, keep server/client rules consistent, and implement usable admin MFA enrollment, challenge and recovery before enforcing it. Consider compromised-password checks without logging passwords.
- **Effort / verification:** **M**. Registration/reset/admin creation policy tests; MFA enrollment/challenge/recovery; verify every privileged sign-in path and ensure verification auto-login cannot bypass the factor.

### SE-04 — P2 — Hosting and multi-instance authentication assumptions are not verified

- **Category / evidence:** Security/scalability, **conditional deployment risk**. Rate-limit counters and unknown-ID cooldown are process-local; IP keys use RemoteIpAddress. The application code does not explicitly configure trusted forwarding or a shared Data Protection store. A hosting platform may provide these.
- **References:** [`RequestProtection.cs:32`](../../UniSphere/Services/RequestProtection.cs#L32), [`RequestProtection.cs:80`](../../UniSphere/Services/RequestProtection.cs#L80), [`StudentAuthentication.cs:54`](../../UniSphere/Services/StudentAuthentication.cs#L54), [`Program.cs:116`](../../UniSphere/Program.cs#L116). Known-user resend locking at [`StudentAuthEmailService.cs:27`](../../UniSphere/Services/Email/StudentAuthEmailService.cs#L27) remains a positive control.
- **Root cause:** Repository setup emphasizes local development and leaves deployment topology implicit.
- **Impact:** An unconfigured proxy can collapse clients into one IP quota; multiple instances multiply per-instance budgets; unshared key rings can invalidate cookies across nodes/restarts. None of these production outcomes was observed here.
- **Recommendation:** Document the supported topology and verify platform behavior. Configure only trusted proxies, durable/shared key protection where required, and distributed/edge budgets when operating multiple instances. Verify private blob ACL/RBAC in the same deployment check.
- **Effort / verification:** **M**. Two-instance/proxy tests with separate client identities, restart/cookie continuity, quota behavior, and anonymous blob-read denial. A single-instance deployment need not acquire unnecessary distributed infrastructure.

### SE-05 — P2 — Workflow boundaries and dependency injection are inconsistent

- **Category / evidence:** Architecture/maintainability. Maintenance creation owns business orchestration and compensation; campus actions instantiate a registered service and locate dependencies from RequestServices.
- **References:** [`MaintenanceController.cs:95`](../../UniSphere/Controllers/MaintenanceController.cs#L95), [`CampusController.cs:55`](../../UniSphere/Controllers/CampusController.cs#L55), [`CampusController.cs:63`](../../UniSphere/Controllers/CampusController.cs#L63), [`CampusRoutingController.cs:25`](../../UniSphere/Controllers/CampusRoutingController.cs#L25).
- **Root cause:** Feature-by-feature extraction without one consistent boundary convention.
- **Impact:** Policy changes require MVC setup to test and can accidentally alter upload/persistence failure behavior.
- **Recommendation:** Extract a scoped maintenance submission use case and constructor-inject campus collaborators. Retain EF Core directly where it keeps simple queries clear; no generic repository or Clean Architecture migration is needed.
- **Effort / verification:** **M**. Preserve existing responses, idempotency, photo compensation, authorization and concurrency tests; add focused failure-path tests at the extracted boundary.

### SE-06 — P2 — Cancellation and request-path cleanup behavior are inconsistent

- **Category / evidence:** Reliability/observability. User-admin EF actions omit cancellation. Lost & Found catches cancellation as a generic save error and drains a bounded number of jobs with an unbounded request-independent token; the catch lacks a specific save-failure event.
- **References:** [`UsersController.cs:17`](../../UniSphere/Areas/Admin/Controllers/UsersController.cs#L17), [`LostAndFoundWorkflow.cs:168`](../../UniSphere/Services/LostAndFound/LostAndFoundWorkflow.cs#L168), [`LostAndFoundWorkflow.cs:186`](../../UniSphere/Services/LostAndFound/LostAndFoundWorkflow.cs#L186), [`ImageCleanup.cs:19`](../../UniSphere/Services/LostAndFound/ImageCleanup.cs#L19).
- **Root cause:** Immediate compensation and background cleanup responsibilities overlap, while older request paths predate consistent cancellation use.
- **Impact:** Aborted or successful requests may continue external cleanup work, and operators cannot readily distinguish cancellation, contention and storage failures. No measured outage is claimed.
- **Recommendation:** Preserve durable cleanup intent, prefer the existing worker for normal draining or impose a small budget, propagate cancellation where supported, and log safe operation/failure categories with correlation. Do not simply cancel compensation and lose cleanup intent.
- **Effort / verification:** **M**. Cancellation injection before/after upload and commit; slow-provider tests; assert no attached image is deleted and pending jobs survive restart.

### SE-07 — P2 — Directory search performs catalog-wide work before paging

- **Category / evidence:** Performance. Even bounded suggestions load the active catalog and additional codes before in-memory physical grouping/paging; nonempty search adds another query.
- **Reference:** [`CampusDirectory.cs:133`](../../UniSphere/Services/CampusDirectory.cs#L133).
- **Root cause:** Physical-campus grouping/alias logic combines DB filtering with in-memory reference normalization.
- **Impact:** Work grows with total catalog size, not only returned suggestions. Actual campus size and user-visible delay were not measured.
- **Recommendation:** Measure first; if needed, cache the small identity catalog with explicit invalidation or move an appropriate grouping/projection stage to SQL. Preserve physical-building grouping and Arabic/code search behavior.
- **Effort / verification:** **M**. Query/row counts and representative latency at enlarged catalog sizes, plus search/grouping regression tests.

### SE-08 — P2 — Cleanup query/index alignment needs attention before backlog growth

- **Category / evidence:** Database/performance. Cleanup filters due jobs, checks report ImagePath references and associates reservations by ImagePath. Model configuration gives the queue path a length but no corresponding lookup/scheduling index; report ImagePath also lacks an index.
- **References:** [`ImageCleanup.cs:19`](../../UniSphere/Services/LostAndFound/ImageCleanup.cs#L19), [`ImageCleanup.cs:31`](../../UniSphere/Services/LostAndFound/ImageCleanup.cs#L31), [`LostAndFoundWorkflow.cs:138`](../../UniSphere/Services/LostAndFound/LostAndFoundWorkflow.cs#L138), [`ApplicationDbContext.cs:35`](../../UniSphere/Data/ApplicationDbContext.cs#L35), [`LostAndFoundModelConfiguration.cs:19`](../../UniSphere/Data/LostAndFoundModelConfiguration.cs#L19).
- **Root cause:** Correctness/claim handling evolved without a matching queue-access indexing review.
- **Impact:** Growing report/job tables can increase scans and lock duration. Current query plans/backlog were not measured.
- **Recommendation:** Inspect plans with a synthetic backlog; add suitable path indexes and a due-job index/order strategy that matches actual scheduling. Do not add a unique queue-path constraint without checking whether multiple intents are valid.
- **Effort / verification:** **S**. Compare plans and logical reads; repeat cleanup/association race tests after any future migration. No index or migration was applied in this audit.

### SE-09 — P2 — Shared CSS has overlapping ownership and legacy overrides

- **Category / evidence:** Frontend maintainability. Broad campus/shared CSS loads on all routes; site.css retains repeated selectors and a legacy section with concrete light colors beneath newer theme/palette layers.
- **References:** [`_Layout.cshtml:12`](../../UniSphere/Views/Shared/_Layout.cshtml#L12), [`site.css:791`](../../UniSphere/wwwroot/css/site.css#L791), [`site.css:808`](../../UniSphere/wwwroot/css/site.css#L808).
- **Root cause:** Visual refinements accumulated across shared files rather than consolidating component ownership.
- **Impact:** Higher risk of cascade regressions and unnecessary global CSS work; no specific contrast violation or performance number is asserted.
- **Recommendation:** Map selector ownership, compare computed styles in both languages/themes, consolidate duplicates and load feature CSS only where appropriate. Preserve the current design.
- **Effort / verification:** **M**. Current-route screenshot/computed-style matrix, keyboard focus, reduced-motion and mobile layout checks before/after each scoped consolidation.

### SE-10 — P3 — StudentId ownership is not established by email OTP

- **Category / evidence:** Identity assurance/product boundary, **conditional on university-membership requirements**. Any valid mailbox and unused numeric StudentId can be submitted; the OTP verifies that mailbox. The first registrant reserves the unique StudentId.
- **References:** [`AccountController.cs:23`](../../UniSphere/Controllers/AccountController.cs#L23), [`AccountController.cs:51`](../../UniSphere/Controllers/AccountController.cs#L51), [`RegistrationAuditChecks.cs:37`](../../tests/UniSphere.CampusChecks/RegistrationAuditChecks.cs#L37), [`ApplicationDbContext.cs:38`](../../UniSphere/Data/ApplicationDbContext.cs#L38).
- **Root cause:** Login identifier, mailbox ownership and university identity are separate concepts but have no explicit verified-enrollment binding in this flow.
- **Impact:** Open registration cannot substantiate enrollment or claimed StudentId ownership; another registrant can reserve an ID. If verified enrollment is an access requirement, raise this to **P1** before deployment.
- **Recommendation:** Document the intended policy. If membership is required, bind IDs through authoritative university claims/roster approval and provide recovery for contested IDs. If open registration is intended, label identity assurance accurately.
- **Effort / verification:** **M** if authoritative binding is needed; **S** for explicit policy/copy only. Test mismatched ID/mailbox, contested IDs, and institutional versus local accounts.

### SE-11 — P3 — Concurrent first-start role creation can fail one instance

- **Category / evidence:** Bootstrap reliability. Role initialization performs RoleExists then Create and throws on a failed result; campus seeding separately uses an application lock.
- **References:** [`DbInitializer.cs:17`](../../UniSphere/Data/DbInitializer.cs#L17), [`ZarqaCampusSeeder.cs:11`](../../UniSphere/Data/ZarqaCampusSeeder.cs#L11).
- **Root cause:** Check-then-create role bootstrap is not coordinated across simultaneous fresh instances.
- **Impact:** One instance can fail startup on a unique-role race. Limited to initial/concurrent bootstrap; not observed in this audit.
- **Recommendation:** Coordinate role initialization or re-read and accept an already-created matching role after the duplicate result. Retain failure for genuinely invalid bootstrap states.
- **Effort / verification:** **S**. Concurrent initialization against a fresh disposable database in a future authorized integration run.

### SE-12 — P3 — Explicit browser hardening and frontend dependency inventory are incomplete

- **Category / evidence:** Security/workflow hardening. Program configures HTTPS/HSTS and account cache/referrer policy, but no explicit CSP is present. Vendored libraries and CDN icons sit outside the NuGet advisory result; Bootstrap's shipped header identifies 5.1.0.
- **References:** [`Program.cs:108`](../../UniSphere/Program.cs#L108), [`_Layout.cshtml:10`](../../UniSphere/Views/Shared/_Layout.cshtml#L10), [`bootstrap.bundle.js:2`](../../UniSphere/wwwroot/lib/bootstrap/dist/js/bootstrap.bundle.js#L2).
- **Root cause:** Server package management and manually shipped browser assets have different maintenance paths; response policy partly depends on hosting/defaults.
- **Impact:** Incomplete visibility into browser dependencies and reduced defense in depth. No specific vendored-library vulnerability or exploitable XSS is claimed.
- **Recommendation:** Inventory shipped frontend versions/licenses and establish advisory/update checks. Inspect actual response headers, then introduce a compatible CSP in report-only mode before enforcing it; account for Leaflet, inline JSON and CDN resources.
- **Effort / verification:** **M**. Dependency inventory matches served assets; no unexpected script/style sources; route/browser regression tests pass with the intended policy. Avoid assuming missing explicit configuration means every default header is absent.

## 14. Improvement Roadmap

| Order | Work package | Findings | Completion evidence |
| --- | --- | --- | --- |
| 1 | Restore the verification gate | SE-01 | Both failing fixtures repaired; all four projects represented; one command produces explicit pass/fail/blocked results; CI rejects a deliberate regression. |
| 2 | Prove the Release/deployment path | SE-02, SE-04 | Clean Release build with protected license configuration; migration/seed responsibilities documented; actual host/proxy/key/blob checks recorded. |
| 3 | Improve account assurance | SE-03, SE-10 | Consistent password policy, complete admin MFA lifecycle, and an explicit decision/test for university membership and StudentId ownership. |
| 4 | Make workflow changes easier to test | SE-05, SE-06 | Maintenance service boundary and consistent DI; cancellation/provider-failure tests preserve idempotency, image association and durable cleanup. |
| 5 | Measure then reduce growth/cascade risks | SE-07, SE-08, SE-09 | Representative query plans/load observations and per-route visual checks justify each optimization/consolidation. |
| Later | Bootstrap and browser hardening | SE-11, SE-12 | Concurrent bootstrap check, dependency inventory and compatible response policy. |

A practical graduation release does not require microservices, a new frontend framework, a generic repository layer or a full architecture rewrite. Prioritize trustworthy evidence that current workflows survive errors, unauthorized requests and deployment. Database/cloud scenarios should run later only in an explicitly approved disposable/staging environment; no current data should be used as a test fixture.

## 15. Final Verdict and Workspace Integrity

**Is UniSphere built according to good Software Engineering practices?** **Yes, in substantial parts, but unevenly.** It contains intentional architecture, meaningful defenses, tested provider boundaries and unusually careful media/database race handling for a graduation project. It also has broken regression fixtures, an incomplete execution gate, release-environment friction and some accumulated workflow/style debt. “Merely vibe coded” would ignore real engineering evidence; “production-ready” would overstate what has been verified.

**Engineering quality score: 74/100.** The five highest-value improvements are the verification gate, reproducible Release build, stronger account assurance, validated hosting assumptions, and focused maintenance/DI boundaries. Security and data-integrity controls should be preserved while those improvements are made.

**Audit integrity:** initial Git status was clean on `dev/aboNaeem` at `64a0dd0`. No application source, project configuration, database, migration, dependency, Git branch or remote was modified by the audit. No commit/push/merge was performed. The intended repository change is this report only. Validation created normal ignored build artifacts and temporary UI/browser fixtures. Final Git status was checked against the initial baseline; the only new repository file is `docs/audits/UNISPHERE_SOFTWARE_ENGINEERING_AUDIT.md`, with no unexpected tracked-file changes.
