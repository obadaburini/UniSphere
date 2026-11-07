# UniSphere: navigation indicators, report success, and profile

## Navigation indicators

`Views/Shared/_Layout.cshtml` asks the existing `ApplicationDbContext` whether any report needs action, then renders one small dot and screen-reader-only text in the matching header link. Lost & Found checks `LostAndFoundStatus.Available`; maintenance checks `MaintenanceStatus.Pending`. The two queries are separate and run only for roles allowed to administer each section. No counter, table, notification record, or visit/read flag was added. Opening a section does not clear a dot. On the next page load it reflects the database status, so it disappears when the last eligible report is delivered or moved out of pending.

The current Lost & Found model has `Available` and `Delivered` only, and models found items rather than separate lost reports. `Available` is therefore the existing actionable state; adding a distinct reviewed state would require a separate workflow decision and migration.

`wwwroot/css/header.css` styles the dots for desktop, mobile, light, and dark headers. The accessible description is in the link and the visual dot is hidden from assistive technology.

## Maintenance report success

`Controllers/MaintenanceController.cs` now responds with JSON to the enhanced form only after `MaintenanceReportSubmissionService` commits the report. It returns `created: false` for a retry with the same `SubmissionId`, so an accidental duplicate click/retry cannot create another report or replay the success animation. Validation, similar-report warnings, and save failures return `saved: false` and errors. Native form POST and server redirects remain available.

`wwwroot/js/maintenance.js` guards repeated submission, displays errors in the form, and calls the **same** `UniSphereFeedback.success()` dialog used by Lost & Found after confirmed success. The shared operation dialog already skips motion under `prefers-reduced-motion: reduce`. `Views/Maintenance/Create.cshtml` has a live status region and makes optional photos optional to client-side validation too. `wwwroot/js/operation-feedback.js` skips its generic native-submit handler for this enhanced form.

## Profile redesign

`Views/Account/Profile.cshtml` and `wwwroot/css/profile.css` now use an identity/navigation rail and separate security and personal-information panels. The password action appears at the top of the main area and in section navigation. The photo picker is one control. The password modal and profile form endpoints are unchanged.

The layout takes the student identity and inline-edit pattern from [Eduportal's student profile](https://github.com/nath-277/Eduportal) and the distinct account/security section pattern from [Open edX account settings](https://github.com/openedx/frontend-app-account), adapted to UniSphere's Razor, Bootstrap, RTL, and theme tokens.

## Validation and images

- 189 maintenance integration checks, including persisted enhanced success, no duplicate report on retry, and validation failure.
- 547 Lost & Found checks and 137 profile feedback checks passed against disposable databases.
- Browser checks covered no dots, Lost & Found only, maintenance only, both/multiple, clearing after status updates, reload, accessible labels, mobile menu, successful maintenance submission on desktop/mobile, reduced motion, and no uncaught JavaScript errors.
- Images are in `UniSphere/work/validation/phase34-screenshots/`: `dots-none.png`, `dots-lost-only.png`, `dots-maintenance-only.png`, `dots-both.png`, `dots-mobile-maintenance.png`, `lost-found-success-animation.png`, `maintenance-success-animation.png`, `maintenance-success-mobile.png`, `profile-desktop.png`, and `profile-mobile.png`.

The Lost & Found success image captures the existing shared success component; its actual save-before-success path remains covered by the Lost & Found integration checks. The maintenance images capture the live enhanced form after the server confirmed persistence.
