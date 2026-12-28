# Security hardening — 2026-11-04

This change updates browser validation, bounds API/upload traffic and removes confirmed unused assets. Campus additions and photographs were committed and pushed first, as `c785f7b`, to `dev/aboNaeem` and `develop`.

## Validation

jQuery Validation is updated from **1.19.5 to 1.22.1** using the official tagged distribution. `validation-security.js` enables `escapeHtml` before unobtrusive validation parses forms. This protects initial and updated error labels, including dynamic messages, while preserving ordinary required-field validation. Updated script URLs include content versions to avoid keeping a cached vulnerable copy.

Provenance, license and SHA-256 checksums are in [the vendored library's SOURCES.md](../UniSphere/wwwroot/lib/jquery-validation/SOURCES.md). The advisory addressed is [CVE-2025-3573](https://github.com/advisories/GHSA-rrj2-ph5q-jxw2). The npm advisory query for the updated version returned no findings at verification time.

## Request limits

[RequestProtection.cs](../UniSphere/Services/RequestProtection.cs) registers the policies used by actual MVC endpoints. Authentication and authorization run before rate limiting, so signed-in users have stable identity quotas and unauthorized upload requests are rejected before expensive processing.

| Policy | Default | Scope |
| --- | --- | --- |
| API reads | 180 requests/minute | Per authenticated user; otherwise per client IP |
| Campus route calculation | 60 requests/minute | Separate per-user/IP budget |
| Upload submissions | 8 requests/minute | Per user, shared across the covered upload actions |
| Upload IP allowance | 120 requests/minute | Shared by upload actions and users on the same IP |
| Upload concurrency | 4 requests | Shared across users and covered upload actions on one application instance, no queue |
| Login | 20 requests/15 minutes | Existing per-IP allowance retained |
| Email authentication | 5 requests/15 minutes/action | Existing per-IP/action allowance retained |

Upload protection covers student Lost & Found create/edit, administrator Lost & Found edit, maintenance create, and administrator building create/edit. It covers OCR draft submissions before the final report is saved. The quota counts POST attempts, including invalid submissions and edits with no new photo; it is not a count of successfully stored images. The concurrency permit spans the complete request and is released when processing finishes.

Read protection covers campus views/endpoints, the public walking-path list, Lost & Found, maintenance, maintenance notifications and campus administration. Each upload action overrides its controller's read policy. Campus route requests use their separate route policy. Static files and unrelated pages are not put behind these policies.

Rejected requests receive **HTTP 429**, `Cache-Control: no-store` and `Retry-After`. Time-window rejections report the remaining window; concurrency rejections recommend retrying after five seconds because release time cannot be predicted. API clients receive JSON with `message` and `retryAfterSeconds`; browser form submissions receive readable localized text. Existing route-fetch code already surfaces the API's `message`.

Limits can be changed using the optional `RequestProtection` configuration section:

```json
{
  "RequestProtection": {
    "ReadRequestsPerMinute": 180,
    "RoutesPerMinute": 60,
    "UploadsPerUserPerMinute": 8,
    "UploadsPerIpPerMinute": 120,
    "ConcurrentUploads": 4
  }
}
```

All values must be positive. No local configuration change is required to use the defaults. The limiter reads the connection's IP, not an untrusted `X-Forwarded-For` value. An actual reverse proxy needs separate trusted-forwarder configuration. These limiters are **in memory per instance**: process restart resets the counters, and multiple instances do not share budgets. They are not a distributed daily OCR-spend cap or a complete DDoS defense. Monitor normal traffic, including shared campus networks, before reducing limits.

## Cleanup

Removed:

- `Services/GoogleMapsLinks.cs`, an unused external navigation link helper.
- `wwwroot/js/campus-google-maps.js`, its unreferenced renderer.
- `tests/UniSphere.CampusChecks/google-maps-browser.html`, the obsolete fixture for that renderer.
- `wwwroot/images/auth/campus-background.png` and `campus-clean-background.png`; current authentication pages use the university gate photograph.
- `wwwroot/images/campus/journalism-law-building.png`; the active building uses `user-supplied/law-media-building.png`.

The legacy authentication-layout check now verifies the actual shared authentication/recovery layout, POST/antiforgery on its forms and the active gate asset. Historical photograph provenance and external-link documentation are marked accordingly.

The optional Google tile-layer loader, GoogleMutant, internal navigation endpoints, OpenCV, GSAP and historical EF migrations remain. They are used, conditional features or compatibility surfaces rather than confirmed dead code.

## Team impact and remaining audit items

There is no database schema migration, SDK/target-framework change, new secret or required local setting. Teammates can pull and build normally. Limits affect excessive requests; legitimate users sharing an IP have separate authenticated read quotas, while uploads additionally have a generous shared-IP ceiling.

This commit does **not** update the machine's .NET runtime, rotate historic credentials, change student eligibility, require MFA or fix the previously failing Lost & Found test groups. In particular, the runtime issue **CVE-2026-88092** from the [original audit](SECURITY_AUDIT_2026-11-04.ar.md) remains an urgent environment task. Adding API throttling does not repair Kestrel itself.

## Verification

| Check | Result |
| --- | --- |
| Request protection, actual MVC endpoint metadata and local HTTP behavior | 60 checks passed |
| Chrome with shipped validation/unobtrusive scripts: valid/required fields and HTML messages | 9 checks passed |
| Campus regressions on disposable LocalDB | 529 checks passed |
| OTP/email authentication on disposable LocalDB, intercepted email transport | 217 checks passed |
| Maintenance HTTP/SQL integration on disposable LocalDB | 158 checks passed |
| Compiled Razor UI/localization rendering | 332 checks passed |
| Current authentication layout, POST/antiforgery forms and active background | 145 checks passed |

Reproduction:

```powershell
dotnet run --project tests/UniSphere.CampusChecks -- --request-protection
node tests/UniSphere.CampusChecks/validation-security-browser-checks.cjs
dotnet run --project tests/UniSphere.CampusChecks -- --isolated-localdb
dotnet run --project tests/UniSphere.CampusChecks -- --email-auth-local
dotnet run --project tests/UniSphere.CampusChecks -- --maintenance-only
dotnet run --project tests/UniSphere.CampusChecks -- --ui-render
node UniSphere/tools/security-offices/auth-layout-checks.cjs
```

These checks use isolated fixtures; they do not certify live Microsoft login, Azure permissions, production proxy settings or real GPS behavior. Existing ImageSharp license warnings remain separate from this change.
