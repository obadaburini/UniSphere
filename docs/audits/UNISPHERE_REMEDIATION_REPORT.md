# UniSphere Engineering Remediation Report

**Baseline:** Audit revision `64a0dd0` (score 74/100)

**Branch:** `dev/aboNaeem`

**Scope:** Safe, verified remediation only. No commit, push, merge, or branch switch.

## Executive summary

The verification baseline is substantially more reliable: stale fixtures now reflect current DOM/controller behavior, every executable check project is included in the solution build, and a single PowerShell entry point distinguishes PASS, FAIL, SKIPPED, and BLOCKED. Maintenance submission orchestration has moved from MVC into a scoped service, campus dependencies are constructor-injected, and Lost & Found request cancellation now propagates without discarding durable image-cleanup intent.

The Debug build and all applicable isolated database and safe checks passed. Release remains **BLOCKED** because no valid vendor-issued Six Labors license was available. The application was not started for browser checks because its configured port was not serving and starting it could invoke normal application initialization against a configured database. Standalone OTP/voice browser checks passed; site-level browser checks are explicitly reported BLOCKED.

No password, MFA, registration-eligibility, StudentId, migration, production-data, or Azure-resource policy was changed.

## Findings fixed

### SE-01 — Verification gate

- Updated the delegated password/theme and campus marker fixtures to model the current document-level delegated event and DOM parent relationships.
- Added `UniSphere.MicrosoftAuthChecks` to the solution's Debug and Release build configurations.
- Added [`tools/run-verification.ps1`](../../tools/run-verification.ps1), a single entry point for the Debug build, database-free .NET checks, Node checks, JavaScript syntax checks, optional browser checks, optional disposable-LocalDB suites, and the separately reported Release build.
- Required-check failures return nonzero. Release licensing and unavailable optional infrastructure are reported as BLOCKED rather than mistaken for Release success.
- Added a GitHub Actions workflow for safe checks and updated the README with the command and ImageSharp release prerequisite.
- Corrected stale test expectations in the CampusPath and Lost & Found executable checks. The CampusPath host now registers the constructor-injected `SecurityOfficeNavigation`; tests assert the controls currently rendered by Razor, and Lost & Found fixtures provide the valid office location/active state now required by server validation.
- The Lost & Found migration fixture now inserts/deletes an office using the historical schema it is testing. Its account-cleanup check asserts that the production cleanup command remains fail-closed when it encounters the unreviewed `MaintenanceReports` user foreign key; no cleanup policy was weakened.

### SE-02 — Release build readiness

- Kept ImageSharp's vendor licensing enforcement enabled.
- Documented that a successful Debug build does not establish Release readiness; CI receives a license only through a secret if configured, and the runner records a missing license as BLOCKED.
- No license key or file was present/used, generated, logged, or committed. No package was downgraded or replaced.

### SE-05 — Service boundary and campus DI

- Added [`MaintenanceReportSubmissionService`](../../UniSphere/Services/MaintenanceReportSubmissionService.cs) as a scoped application service. It owns report/photo/notification persistence, idempotency outcome, compensation, and safe failure logging.
- Kept authorization, request validation, localized MVC errors, TempData, and redirects in [`MaintenanceController`](../../UniSphere/Controllers/MaintenanceController.cs).
- Registered the service in application and maintenance-check hosts.
- Injected `CampusDirectory`, `SecurityOfficeNavigation`, and localization into the student campus controllers rather than resolving or constructing registered collaborators inside actions. Updated direct controller fixtures and the CampusPath test host to match.

### SE-06 — Cancellation and image cleanup

- A canceled Lost & Found blob upload now retains and advances its durable cleanup reservation, then rethrows `OperationCanceledException` instead of converting request cancellation to an upload `IOException`.
- A cancellation after upload but before report association schedules the uploaded image for cleanup, performs bounded best-effort draining, detaches the uncommitted report, and propagates cancellation.
- Non-cancellation persistence/storage failures retain the existing user-facing response and cleanup semantics, with structured failure-type logs. Cleanup database failures are logged while the durable reservation remains available to the worker.
- Added LocalDB checks for cancellation during upload and after upload, including verification that cleanup claims persist and no unassociated image/report is left behind.
- The existing cleanup worker and retry behavior remain enabled.

## Findings partially addressed

### Release and CI

The CI workflow and runner are in place and the runner's output accurately distinguishes a blocked Release build. The workflow itself was not executed on GitHub in this session. Release can only move to PASS after an authorized vendor-issued license is supplied through an approved secret/configuration source and the actual Release build succeeds.

### Browser verification

The browser runner now checks prerequisites before running site-dependent browser scripts. OTP and voice browser checks passed. The campus/application browser checks were BLOCKED because `http://127.0.0.1:5188` was not serving. The application was not started because normal startup runs `DbInitializer.InitializeAsync`; using its current configuration without an explicitly disposable host would risk touching configured development data.

## Findings deliberately deferred

### SE-03 — Password assurance and administrator MFA

Current configuration sets a six-character minimum and disables the non-alphanumeric requirement; ASP.NET Identity's default digit, uppercase, and lowercase requirements remain in effect. Registration, reset, and administrator creation share Identity validation, while view-model validation also enforces a six-character minimum. No policy was changed to avoid silently changing established account behavior.

Before requiring administrator MFA, implement and test the complete lifecycle:

1. **Enrollment:** restrict to privileged accounts; require recent password reauthentication; generate a per-user TOTP secret; show a QR/manual setup key only once; do not activate MFA until a valid challenge is verified.
2. **Challenge:** route `RequiresTwoFactor` from every local privileged login path to a rate-limited TOTP challenge. Do not issue the authenticated privileged cookie before success. Define trusted-device duration explicitly or omit remembered devices initially.
3. **Replay protection:** accept only a narrow time window and persist the last accepted time step (or equivalent replay marker) so a code cannot be replayed.
4. **Recovery:** issue one-use recovery codes, store only protected hashes, invalidate each code on use, and provide a separately authorized recovery process with audit events and session revocation. No support or “skip MFA” bypass.
5. **Coverage:** test enrollment verification, invalid/replayed codes, throttling, recovery-code single use, secret rotation, lockout, session invalidation, admin creation, reset, and every local/Microsoft sign-in path that can reach an administrator role.

Until that implementation is complete, do not set `TwoFactorEnabled` as a substitute for an end-to-end challenge flow.

### SE-04 — Deployment assumptions

- Application code does not explicitly configure forwarded headers or a shared Data Protection key store. Configure trusted proxies only for the actual host topology; test cookie continuity across restarts/instances where required.
- Request rate-limit partitions are process-local and use `RemoteIpAddress`. Behind a reverse proxy, verify that the host supplies trusted client IPs; multiple instances require an edge/distributed quota if aggregate limits are a requirement.
- Blob access uses `DefaultAzureCredential` and code comments indicate a private container/no SAS URLs, but actual container ACL, role assignments, and anonymous-read denial were not inspected.
- These are deployment verification items, not evidence that a live environment is misconfigured. No Azure resource or live host was changed.

### SE-07–SE-12 — Measurement, CSS, schema, bootstrap, and browser hardening

- No campus query plan/load measurements were available; no cache, index, or query rewrite was made.
- No CSS consolidation or redesign was performed. Existing appearance was left unchanged.
- No migration was authored or applied to a configured/shared database. Schema/index recommendations remain subject to a disposable database, query-plan evidence, and separate approval.
- Concurrent first-start role creation (SE-11) remains a low-frequency bootstrap risk without a concurrent fresh-database test.
- A CSP and frontend dependency/advisory inventory (SE-12) remain follow-up work. No frontend packages were upgraded.
- `StudentAccountCleanup` correctly refuses to continue when it finds an unreviewed FK, currently including maintenance-report ownership. Review the intended retention/archive behavior for maintenance reports before expanding that allowlist or allowing cleanup to proceed.

### SE-10 — StudentId assurance

Registration currently accepts a syntactically valid numeric StudentId and separately verifies control of the supplied email address. Email OTP does **not** prove StudentId ownership or enrollment. The unique StudentId can be reserved by the first registrant. Whether enrollment verification is required is a product decision; registration eligibility and user-facing claims were not changed.

## Files changed

- `.github/workflows/verification.yml`
- `README.md`
- `UniSphere.sln`
- `tools/run-verification.ps1`
- `UniSphere/Program.cs`
- `UniSphere/Controllers/CampusController.cs`
- `UniSphere/Controllers/CampusRoutingController.cs`
- `UniSphere/Controllers/MaintenanceController.cs`
- `UniSphere/Services/MaintenanceReportSubmissionService.cs` (new)
- `UniSphere/Services/LostAndFound/LostAndFoundImageStorage.cs`
- `UniSphere/Services/LostAndFound/LostAndFoundWorkflow.cs`
- `tests/UniSphere.CampusChecks/MaintenanceChecks.cs`
- `tests/UniSphere.CampusChecks/Program.cs`
- `tests/UniSphere.CampusChecks/VerifiedCoordinateChecks.cs`
- `tests/UniSphere.CampusChecks/campus-marker-icons.test.cjs`
- `tests/UniSphere.CampusChecks/platform-client-checks.cjs`
- `tests/UniSphere.CampusPathChecks/Program.cs`
- `tests/UniSphere.LostAndFoundChecks/AuditDataChecks.cs`
- `tests/UniSphere.LostAndFoundChecks/CleanupRetryChecks.cs`
- `tests/UniSphere.LostAndFoundChecks/FixtureBlobStorage.cs`
- `tests/UniSphere.LostAndFoundChecks/Program.cs`
- `tests/UniSphere.LostAndFoundChecks/UploaderMigrationChecks.cs`
- `docs/audits/UNISPHERE_REMEDIATION_REPORT.md` (this report)

No application UI styling, dependency manifest, migration, or real database data was changed.

## Verification results

Command:

```powershell
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File tools\run-verification.ps1 -Database
```

Final result: **19 PASS, 1 BLOCKED, 1 SKIPPED; exit code 0**.

| Area | Result |
|---|---|
| Debug solution build | PASS |
| Request-protection checks | PASS — 60 checks |
| Intercepted SMTP checks | PASS — 17 checks; no real email sent |
| Razor rendering | PASS — 545 checks |
| Campus marker icons | PASS — 120 checks |
| Fake Lost & Found OCR/provider checks | PASS — 33 checks |
| Node client fixtures | PASS — password/theme 30; preferences 24; voice 58; marker DOM; code resolution |
| Document/readiness checks | PASS — 9 document-processing and 8 advisory checks |
| Application JavaScript syntax | PASS — 33 files |
| Campus disposable LocalDB | PASS — 535 checks |
| CampusPath disposable LocalDB | PASS — 276 checks; fixtures rolled back |
| Maintenance disposable LocalDB | PASS — 186 checks, including duplicate submission, partial upload, and persistence-failure compensation |
| Lost & Found disposable LocalDB | PASS — 547 checks, including cleanup races, migration, cancellation, and authorization |
| Microsoft authentication disposable LocalDB | PASS — 213 checks; provider tokens are simulated |
| Release build | **BLOCKED** — valid vendor-issued Six Labors license unavailable; enforcement remains active |
| Browser checks in default run | SKIPPED — optional |

Additional command:

```powershell
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File tools\run-verification.ps1 -Browser
```

Standalone OTP browser checks passed (48); voice browser checks passed. Campus UI/browser checks were BLOCKED because the app endpoint was not listening. No real-device camera/voice behavior, live Microsoft authentication, production Azure permissions, real email delivery, or production hosting behavior is claimed as verified.

All LocalDB suites used disposable, uniquely named test databases and performed their documented cleanup/rollback. No shared or configured application database was used. `dotnet test` was not treated as evidence because these checks are executable console projects.

## Remaining risks and next actions

1. Obtain/confirm an appropriate Six Labors license and run the actual Release build in an authorized environment.
2. Run site-level browser checks against a disposable-host configuration that cannot load user secrets or connect to a shared database.
3. Implement a tested administrator MFA lifecycle and approve the password-policy target before changing Identity rules.
4. Record the deployment topology and verify proxy trust, Data Protection persistence, aggregate rate limits, and Blob private access in staging.
5. Decide StudentId/enrollment assurance and maintenance-report user-retention policy.
6. Measure directory and cleanup query plans before any index/cache/query changes; perform CSS consolidation only with visual regression coverage.

## Workspace integrity

The branch remains `dev/aboNaeem` at `64a0dd0`; no branch switch or commit was made. The initial workspace already contained the untracked audit report under `docs/audits/`; this remediation adds the report named above. All other listed changes were made for this remediation. `git diff --check` passed. No dependencies were installed and no real database or Azure resource was modified.
