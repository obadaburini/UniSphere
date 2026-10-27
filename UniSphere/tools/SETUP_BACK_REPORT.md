# Lost & Found Setup and Back controls — 27 October 2026

These focused changes build on the previous local UI refinement. No commit, push, migration, schema, controller, authorization or business-logic change was made.

## Setup page

The previous view placed a full-width add form above an unstructured list, with the Back link at the bottom and no dedicated empty state or inline Name error. It exposed only actual security-office configuration: Add and Delete, with no Save/Edit functionality.

The updated `/Admin/LostAndFound/Setup` provides:

- The existing shared `_BackLink` at the top, returning to `/Admin/LostAndFound`.
- A localized title and short description.
- Two restrained panels: Add security office and existing Security offices.
- A sensible page width, two desktop columns and a single-column phone/tablet layout.
- The original Name field, Required/maximum-length validation, `asp-validation-summary="All"`, an inline `asp-validation-for="Name"`, and existing client validation scripts.
- A real count from `Model.Offices.Count`, wrap-safe office names, accessible named Delete buttons and an empty state.
- The existing information about offices referenced by reports being protected from deletion.
- The same `AddOffice`/`DeleteOffice` POST actions, route IDs, model binding, automatic antiforgery tokens and existing confirmation behavior.

Icons used: `bi-plus-lg`, `bi-trash`, `bi-info-circle`, `bi-building` for the empty state and `bi-arrow-left` for Back. No Save/Edit action or additional setting was invented.

## Back controls

Reused and improved the existing `.back-link` design and `_BackLink` partial. Back controls have one restrained secondary appearance, 44 px minimum height, an icon with accessible wording, semantic theme colors, hover feedback and visible keyboard focus. Removed the Campus-specific circle/old Back styling and added visible destination text to Navigator's former icon-only Back link. Its mobile heading reflows without changing its destination.

Back links were audited across authentication, Campus management/directory/details, Navigator, Lost & Found details, Setup, Privacy and Error views. Existing destinations and useful wording remain intact. Plain Back-to-sign-in links now use the same class and arrow. Previously hard-coded Back-to-home labels in Privacy/Error now use the existing translation resource.

LTR uses `bi-arrow-left`. The existing shared `html[dir=rtl] .bi-arrow-left { transform:scaleX(-1) }` rule makes it point right in Arabic. No duplicated per-view direction logic or second flip was added.

AccessDenied's existing browser-history Back button keeps `history.back()` and receives the shared appearance. Its separate Return Home action remains a Home action with the house icon and original prominence; it is not a history/parent Back control. Normal breadcrumbs, Home links, pagination, cancel actions and navigation cards were not reclassified as Back controls.

## Files changed for this focused work

- `Areas/Admin/Views/LostAndFound/Setup.cshtml`
- `Areas/Admin/Views/LostAndFound/Details.cshtml`
- `Areas/Admin/Views/Campus/BuildingDetails.cshtml`
- `Areas/Admin/Views/Campus/BuildingForm.cshtml`
- `Areas/Admin/Views/CampusDirectory/Index.cshtml`
- `Views/Account/AccessDenied.cshtml`
- `Views/Account/AuthNotice.cshtml`
- `Views/Account/ForgotPassword.cshtml`
- `Views/Account/VerifyEmail.cshtml`
- `Views/Account/VerifyResetCode.cshtml`
- `Views/Campus/Map.cshtml`
- `Views/Home/Privacy.cshtml`
- `Views/LostAndFound/Details.cshtml`
- `Views/Shared/Error.cshtml`
- `wwwroot/css/site.css`: shared Back appearance.
- `wwwroot/css/admin.css`: Setup panels, list and responsive layout; removed old Campus Back styling.
- `wwwroot/css/navigator.css`: shared Back appearance and mobile heading reflow.
- `wwwroot/css/theme.css`: removed the redundant authentication-only Back layout override; retained existing RTL direction rules.
- `Resources/SharedResource.resx` and `SharedResource.ar.resx`: Setup-specific text and accessible delete labels.
- `../tests/UniSphere.CampusChecks/UiRenderChecks.cs`: populated/empty Setup view assertions.
- This report.

Existing Login/Register/recovery-layout links and the `_BackLink` partial inherit the shared styling without a new component. Earlier local modifications from the preceding UI pass are still present; this list describes the focused Setup/Back changes.

## Validation

- Full solution build: passed, zero warnings/errors. Final application/Razor-test rebuild also passed with zero warnings/errors.
- Existing Lost & Found integration suite: **531 passed** on an isolated disposable test database. This includes Admin AddOffice persistence, POST/antiforgery requirements, student denial, referenced-office deletion protection, invalid IDs and deleting an unused office.
- Expanded Razor UI/culture suite: **316 passed**, including populated and empty Setup views in English/Arabic, exact Add/Delete routes, Name binding/validation and antiforgery markup.
- Source comparison: **18 existing Back-link route definitions unchanged**, with AccessDenied's pre-existing history behavior retained. Setup's shared Back partial explicitly targets the same Admin Lost & Found Index action as before.
- `git diff --check`: passed.

No browser-based visual, keyboard, hover, viewport or computed-arrow-direction verification is claimed for this round. Chrome control was attempted, but the user stopped Computer Use with the physical Escape key. No further browser automation was performed afterward. Browser review remains pending; Razor output, server/controller behavior and source-level direction/route checks were completed without taking control of the computer.

## Manual review

Open `https://localhost:7261/Admin/LostAndFound/Setup` using an authorized account. Review desktop/tablet/mobile, English/Arabic and light/dark. Check the empty and populated lists, long names, required Name validation, Add, protected-office deletion feedback, cancel/confirm deletion on disposable test data, and Back to `/Admin/LostAndFound`.

Representative Back links to inspect: Campus BuildingDetails/BuildingForm, CampusDirectory, Campus Navigator, student/admin Lost & Found Details, Login/Register, ForgotPassword, VerifyEmail/VerifyResetCode, AccessDenied and Privacy/Error. Confirm the arrow points left in English and right in Arabic, focus is visible, Enter works and each destination is unchanged.
