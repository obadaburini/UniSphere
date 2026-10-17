> Historical audit: the canonical student domain was corrected to `@zu.edu.jo` on 2026-10-11. Earlier domain references below describe the implementation at that time; see `STUDENT_EMAIL_DOMAIN_AUDIT.md`.

# Targeted UniSphere polish audit — 2026-10-10

This pass supersedes the earlier shared-navbar requirement for Login and Register. Existing functionality and earlier normalization changes remain preserved.

| Item | Before | Status | What changed | Test result |
| --- | --- | --- | --- | --- |
| A. Admin buttons | FAIL | FIXED | Dedicated flex column stacks Campus Management above Manage Routes with equal full widths and a consistent gap; routes unchanged. | PASS: actual browser bounding boxes and existing link targets, all eight viewport/language/theme combinations. |
| B. Auth navbar | FAIL | FIXED | Login/Register explicitly select standalone presentation within the shared document shell: no global header/navbar or site footer, one compact theme/language control group, Back to Home retained. Shared controls extracted into a partial used by both presentations. | PASS: Razor absence checks, browser controls/overflow checks, existing culture POST/antiforgery tests. |
| C. Student ID / @edu.zu.jo | PASS | PASS | Retained existing numeric/server validation, generation and duplicate checks; polished the existing non-editable suffix inside its LTR input group for both app directions. | PASS: browser validates numeric input and attached, equal-height suffix; backend audit plus real Identity registration/new and legacy login. |
| D. Password visibility | PASS | FIXED | Retained accessible toggles and localized changing labels; polished attached sizing, joined corners, RTL eye placement and group focus ring. | PASS: native Space-key reveal/hide for all three fields, both languages/themes and widths; client checks preserve values. |
| E. Voice navigation | PARTIAL | FIXED | Localized maneuver and walking sentences now have punctuation pauses, followed by a preview of the next actual routed turn. Existing step progression, repeat suppression, route distances and language/voice choice retained. | PASS: 52 deterministic voice checks and real desktop/mobile Chrome speech-boundary tests; routed edge weights/steps backend checks. |
| F. Time-based theme | PASS | PASS | Existing early local-time default and persisted manual preference already satisfy requirements; retained production logic and expanded coverage. | PASS: 05:59/06:00/17:59/18:00, noon saved Dark, night saved Light; browser persistence across seven pages; storage-disabled manual preference. |
| G. Global CSS polish | PARTIAL | FIXED | Reused existing semantic palette; added radius/spacing/elevated-surface tokens, shared card radius, compact auth utilities, form/input-group consistency, focus and disabled states, auth heading spacing and mobile padding. No module redesign. | PASS: 182 browser checks across Home, Login, Register, Campus Directory, Navigator, Lost & Found and Admin; rendered screenshots reviewed for desktop/mobile and RTL/LTR. |

## Files

Created:

- `UniSphere/Views/Shared/_PreferencesControls.cshtml`
- `docs/TARGETED_POLISH_AUDIT.md`

Modified production views/resources:

- `UniSphere/Areas/Admin/Views/Dashboard/Index.cshtml`
- `UniSphere/Views/Shared/_Layout.cshtml`
- `UniSphere/Views/Account/Login.cshtml`
- `UniSphere/Views/Account/Register.cshtml`
- `UniSphere/Views/Campus/_VoiceTranslations.cshtml`
- `UniSphere/Resources/SharedResource.resx`
- `UniSphere/Resources/SharedResource.ar.resx`

CSS changed: `UniSphere/wwwroot/css/theme.css` only in this pass.

Production JS changed: `UniSphere/wwwroot/js/campus-voice.js` only in this pass.

Backend controllers/services/models changed: **none in this pass**. Existing numeric Student ID and saved-graph route implementation were verified and retained.

Tests modified:

- `tests/UniSphere.CampusChecks/UiRenderChecks.cs` (superseded navbar expectations now assert standalone auth; unrelated assertions retained)
- `tests/UniSphere.CampusChecks/platform-browser-checks.cjs` (seven-page matrix, actual stacking/suffix geometry, saved theme navigation, optional screenshots)
- `tests/UniSphere.CampusChecks/platform-client-checks.cjs` (additional time boundaries)
- `tests/UniSphere.CampusChecks/voice-checks.cjs` (paused phrases and next-turn preview assertions)

Removed files: **none**. Migrations: **none**. Previous dirty files are listed in the earlier audit and were not reverted.

## Validation and limits

- Required clean succeeded; build succeeded with **0 warnings and 0 errors**. The first attempts encountered a running workspace preview locking the executable; stopping it allowed the build/tests to complete, and the preview was restarted afterward.
- `dotnet run --project tests/UniSphere.CampusChecks --no-restore -- --ui-render`: **232 checks passed**. Includes existing shared navigation for other pages, role/transport visibility and culture/antiforgery validation.
- `--platform-audit`: **20 checks passed**, including numeric backend validation, generated email, legacy extraction and selected-edge routed distances/steps.
- `--registration-audit`: real Identity creation, Student-only role, duplicate and legacy protection, new/legacy login, plus six SQL filter/sort/search combinations passed. All fixture writes rolled back.
- `platform-client-checks.cjs`: **24 checks passed**.
- `voice-checks.cjs`: **52 checks passed**.
- `voice-browser-checks.cjs`: passed at **1440px and 390px**, with native utterance locale and mocked speech boundary/late voice selection.
- `platform-browser-checks.cjs`: **182 checks passed**, 1440px/390px × English/Arabic × light/dark, plus saved preference across Login, Register, Home, Directory, Navigator, Lost & Found and Admin Dashboard. Browser fixtures render real Razor views with sample models; they do not exercise live Azure services or physical GPS. Optional captures are under the temporary `unisphere-polish-preview` directory.
- `git diff --check`: passed (Git emitted ordinary LF/CRLF conversion notices).

Voice distances and progress still use the saved campus graph edge weights shared by the displayed route, metrics and server-provided steps. Duration remains the documented 1.4 m/s estimate. Turns/headings come from that selected graph path; no destination side was invented. Speech describes one current walking step plus its next maneuver, rather than reading every route step at once. Actual installed voices, audible pause quality and physical GPS movement remain device checks. Missing Arabic voices retain an Arabic locale and show the localized visual fallback.

The unrelated existing general-suite PNG decode failure documented in the previous audit was not changed or re-run. No tests were removed or disabled. No database drops, old migration edits, commits, pushes, merges or branch switches were performed.
