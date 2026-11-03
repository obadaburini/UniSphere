# Security office walking navigation verification

The report's selected existing office is resolved server-side through `office-report-{reportId}`. The visible-report authorization rules are retained. Client-supplied target coordinates cannot select or move an office.

The normal Campus Navigator resolves this temporary destination separately from its building directory and default markers. Clearing the office destination or leaving the page removes its temporary marker. Room/faculty values are displayed as saved; they are not interpreted as building room input.

## Reviewed access points

These mappings are configuration only, pinned to each office's saved coordinates. No office, entrance, path, or schema record was changed.

| Existing office | Walking access | Route endpoint |
| --- | --- | --- |
| 2 — main gate | Saved node 142; user confirmed direct outdoor pedestrian access from the adjacent path | Exact office coordinates, via an approximately 10.83 m in-memory verified connector |
| 6 — economics, room ق | Existing building 5 entrance 34, node 204 | Accessible entrance; exact office position remains the destination marker, with indoor room information |

The same Dijkstra implementation, saved edge weights, location projection, route distance calculation, and guidance steps used for buildings are reused. The outdoor connector exists only during route calculation. No invented indoor segment is drawn. Missing or invalid access mappings show the location and an explanatory message without inventing a route.

## Actual-office read-only verification

`node tools/office-navigation/run.cjs --inspect --verify`

Both existing offices were checked independently against the configured application database, without writes or migrations:

* Office 2 from node 204: 422.54 m, 8 guidance steps; exact office endpoint and reviewed outdoor connector.
* Office 6 from node 142: 411.71 m, 8 guidance steps; endpoint node 204 / entrance 34, with exact office coordinates retained separately.
* Before/after snapshots of both offices' IDs, names, coordinates, room/faculty information, and active state matched.

Distances above depend on the explicit test origins; student routes use their selected/current origin.

## Other changes from the attached task

RememberMe was already passed correctly to Identity. Its cookie lifetime is now explicit: 14 days, sliding expiration; the existing IsPersistent flag determines persistent versus browser-session cookies. Existing security-stamp checks, email confirmation, and logout remain active. No credentials are stored in the browser.

The student details Edit link keeps the existing owner guard and route. A scoped width/alignment rule fixes stretching caused by the parent flex card, with a compact outline button.

## Completed checks

* `node tools/office-navigation/run.cjs`: 115 HTTP/Identity/route integration checks passed against a disposable LocalDB database, subsequently deleted. Includes RememberMe true/false for Student and LostFoundAdmin in Arabic/English, fresh cookie-jar restart simulation, logout, stamp invalidation, authorization, route geometry, fallback, and unchanged saved graph/office data.
* Existing CampusPathChecks `--isolated-localdb`: 276 checks passed.
* Existing CampusChecks `--email-auth-local`: 217 checks passed; no real email sent.
* Existing voice-checks.cjs: 58 checks passed.
* Existing platform-client-checks.cjs: 24 checks passed.
* JavaScript syntax checks and `git diff --check` passed.

Browser access was unavailable in this session. Actual desktop/mobile visual interaction, a physical browser restart, and installed device speech voices were not manually verified. Cookie restart behavior was exercised with new HTTP cookie containers; voice behavior was checked with the existing speech test harness.

No application-database migration, commit, or push was performed.
