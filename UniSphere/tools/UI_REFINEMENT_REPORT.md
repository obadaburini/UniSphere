# UniSphere UI/UX refinement — 27 October 2026

All changes are local for review. No commit, push, new migration, routing algorithm change or production data edit was made for the UI. This report supersedes the older header report where the latest request changes the language button to destination text (AR/EN).

## 1. Problems found

The login placeholder exposed a realistic student number and administrator email. Authentication pages used a large promotional side panel. Action icons and button prominence varied between pages; several Campus administration views were English-only. Empty states lacked recovery actions. Report actions used fixed-height rows that were fragile with longer Arabic labels. The Directory heading dominated the page, and cards offered navigation without a building-details link. Building details repeated navigation actions and placed its image below the introductory content. Mobile Navigator placed controls ahead of the map. Repeated spacing, radii and legacy authentication styles needed consolidation.

## 2. Shared design system

Reused `theme.css`, `ui.css`, Bootstrap and existing semantic surface/text/blue tokens. Added spacing tokens for 4/8/12/16/24/32/48 px, three radius tokens and semantic danger/success/warning colors for both themes. Standardized input height, labels, helper text, validation summaries, inline errors, page-heading scale, alerts, badges, modal spacing and restrained button interaction. Removed the obsolete authentication-panel styles and segmented-toggle selected-state rules. Existing management pages use cards/lists rather than dense data tables; retained that architecture and improved shared table styles without inventing new tables.

## 3. Bootstrap Icons status

Already loaded by the shared layout from the existing Bootstrap Icons stylesheet. Reused that integration; no new dependency or icon library. No emoji action icons were found in the audited views/scripts. Replaced inconsistent legacy icon variants where appropriate and added icon-plus-text actions while retaining specialized icons for camera, voice and other domain-specific controls.

## 4. Standardized icon mappings used

| Action | Bootstrap Icon |
| --- | --- |
| Edit | `bi-pencil` |
| Save / Save Changes / Save Entrance / Save Segment / Save report | `bi-floppy` |
| Delete / Delete entrance / Delete report | `bi-trash` |
| Add / Add Building / Create Admin / Add entrance | `bi-plus-lg` |
| Search | `bi-search` |
| View Details / Show password | `bi-eye` |
| Hide password | `bi-eye-slash` |
| Back | `bi-arrow-left` (mirrored in RTL) |
| Cancel / Clear | `bi-x-lg` |
| Account | existing `bi-person` |
| Logout | existing `bi-box-arrow-right` |
| Light / Dark | `bi-sun` / `bi-moon` |
| Location / Recenter | `bi-geo-alt` |
| Campus Directory | `bi-buildings` |
| Campus Navigator primary action | `bi-signpost` |
| Success / Verify / Submit | `bi-check-circle` |
| Warning | `bi-exclamation-triangle` |
| Error | `bi-x-circle` |
| Information | existing `bi-info-circle` |
| Send code | `bi-envelope` |
| Reset password | `bi-lock` |
| Upload image | `bi-upload` |
| Resend code | `bi-arrow-clockwise` |
| Filter | `bi-funnel` |

No fake settings, profile, download or overflow-menu actions were added merely to use an icon.

## 5. Login/demo credential cleanup

Replaced the specific student ID/admin-email placeholder with a localized “Enter your student ID or email” and generic helper text. Added a generic password placeholder. No replacement example account or password was introduced. Render tests verify ordinary Login/Register output contains neither the old student number nor the administrator address. Authenticated account cards still show the actual signed-in user's email, as intended.

## 6. Authentication UI

Login, Register, activation, email verification, reset-code verification, Forgot Password, Reset Password and AuthNotice share a focused single-column shell with UniSphere/Zarqa University branding. Existing forms, actions, field names, validation, recovery links and hidden grants/tokens remain intact. The six-digit OTP stays one underlying input, preserving paste, autofill, model binding and validation; its styling is centered and more legible. Password eye toggles keep their behavior and now update their title as well as accessible label. Admin creation also receives the existing password toggle.

## 7. Navbar

Preserved navigation destinations, role checks, compact account card, hover/click behavior, secure logout and manual/automatic theme persistence. Dark mode now uses the requested `bi-moon`. Per the new specification, English displays one AR button; Arabic displays one EN button. It still POSTs through the existing Culture controller and cookie mechanism. No segmented control or second language system.

## 8–11. Home and Campus

Home now presents Campus Navigator as a clear primary action and Campus Directory as a secondary action within the existing hero. Existing Lost & Found entry remains visible; no invented statistics. Service spacing and hover feedback are restrained.

Directory uses a smaller heading, existing images, consistent card geometry and spacing, a real View Details link where a building ID exists, the existing Navigate action and a useful clear-filters empty state.

Building details now lead with the actual building image/name/description/codes and one existing Navigate action, followed by available faculties/services and the existing map. No building information was fabricated.

Navigator changes are presentation-only: optional room-code badge, accessible back control title, loading spinner replaced naturally when existing status text updates, consistent action icons and map-first mobile ordering. Desktop keeps controls beside the large map. Fullscreen exceptions retain the previous layout behavior. Routing, room parsing, section-specific entrances, graph, recalculation and voice scripts were not changed.

## 12–13. Lost & Found and Admin

Report cards use consistent icons and existing Available/Delivered status semantics. Supporting Details actions are secondary; report creation remains primary. Flexible action rows accommodate translations. Existing loading/processing and privacy behavior remain. Admin search empty states provide a real clear-filters action.

Campus code/faculty/alias management and delete-confirmation pages now use the existing localization resources. Building forms and entrances have consistent Save/Add/Edit/Delete actions. Admin creation has consistent labels, a sensible maximum width, password visibility and validation presentation. Existing responsibility selectors and role-based navigation remain unchanged.

Destructive report/office/entrance POST forms now open a shared localized Bootstrap confirmation modal. Cancel/Escape does not submit; confirmation resubmits the original form and submitter exactly once, preserving its action and antiforgery token. The Campus delete page already provides a dedicated confirmation, so it does not receive a redundant second prompt. Native walking-segment confirmation is intentionally retained to avoid changing asynchronous graph-editor behavior in this pass.

## 14–17. Responsive, direction, themes and accessibility

Validated important student pages at 390, 768, 1024, 1280, 1440 and 1920 px, plus header bounds down to 320 px. Expanded UI tests cover 20 authentication/student/admin views at mobile and desktop widths in both languages/themes. Forms have minimum 44 px controls; mobile Navigator reflows with map before compact controls. No horizontal overflow was found in the tested fixtures.

Arabic labels use the existing resource files and culture-driven document direction. New component spacing uses logical properties where practical; existing directional arrow handling remains. Both themes use semantic surfaces, borders, feedback and readable control text. Keyboard focus remains visible. Icon-only controls have labels/titles; modal focus, cancellation and return focus use the existing Bootstrap behavior. OTP and password autofill are preserved.

## 18–19. Files and shared components

New shared components: `_BuildingOverview.cshtml`, `_DeleteConfirmation.cshtml`, `.empty-state`, `.status-badge`, `.form-page`, `.optional-label` and the spacing/radius/feedback tokens. `site.js` adds confirmation only for explicitly marked POST forms. Full changed-file inventory is appended below.

## 20–21. Build and tests

Full solution build with `dotnet build ../UniSphere.sln --no-restore -p:UseAppHost=false`: passed with zero warnings and zero errors. `UseAppHost=false` lets tests use the built DLL directly.

| Suite | Result |
| --- | --- |
| Existing Campus checks | 235 passed |
| Existing CampusPath checks, `--isolated-localdb` | 276 passed; fixtures rolled back |
| Existing Lost & Found checks | 531 passed on disposable test database |
| Existing email/OTP/auth checks, `--email-auth-local` | 168 passed; no real mail sent |
| Expanded Razor render/culture tests | 308 passed |
| Existing platform client checks | 24 passed |
| Existing voice checks | 58 passed |
| Clock/theme/storage checks, also reached through existing preferences entry point | 24 passed |
| Existing card readiness checks | 8 passed |
| Existing document processing checks | 9 passed |
| Existing responsive/map/fullscreen visual browser checks | 1244 passed |
| Expanded header browser checks | 397 passed |
| New refinement browser checks | 740 passed |

Razor/browser fixtures exercise real compiled views with isolated principals and models. Browser checks include console exceptions, overflow, themes/direction, password toggles, account/Campus dropdowns, OTP attributes, and original secure delete POST submission intercepted before any database mutation. Screenshots were reviewed for desktop Home, English/Arabic mobile Login, dark Admin creation and existing Navigator scenarios. Test fixtures were updated where they assumed the removed marketing panel, one Directory action, controls-first mobile layout or obsolete OS-theme policy.

Full application startup was attempted. With LocalDB access, it fails in the existing initializer with SQL error **207: Invalid column name 'StudentId'**. No application schema repair or migration was applied. Real login/OTP delivery, account logout and live data-driven pages remain for manual confirmation after the development database matches the current application model. Automated authentication/controller tests pass against test databases. Optional live-service and real camera/geolocation/installed-voice checks were not claimed as executed.

## 22. Intentionally unchanged

No controller, service, model, migration or routing implementation changed. No Transportation/Bus feature was restored. No production accounts, credentials, campus records, routes or images were added for appearance. Existing profile/settings pages were not invented. Admin navigation remains the existing horizontal workspace pattern. Security/authorization, OTP lifetime/attempts/hash/rate limits, secure logout, image privacy and server validation are preserved.

## 23. Exact manual review pages

After resolving the existing development database schema mismatch through the normal project workflow, start with `dotnet bin/Debug/net8.0/UniSphere.dll --urls http://127.0.0.1:5189` from the application directory.

1. `/Account/Login`, `/Account/Register`, `/Account/ForgotPassword`, `/Account/ResendVerification`: verify the generic placeholders, focused layout, validation and keyboard order. Toggle password visibility with the keyboard.
2. `/Account/VerifyEmail`, `/Account/VerifyResetCode`, `/Account/ResetPassword`: use the normal authentication flow to reach valid challenge/grant pages. Paste a six-digit code, test invalid input, resend behavior and password visibility; do not bypass security.
3. `/`: inspect the hero's Navigator/Directory actions and Lost & Found entry at desktop/mobile widths.
4. `/Campus/Directory`: search, clear filters, open View Details and Navigate. Review `/Campus/Building/<existing-building-id>` with a real configured building.
5. `/Campus/Map`: choose a configured building, enter section/room codes for Farouq and Khwarezmi, verify the current entrance and route, floor guidance, clear actions, fullscreen and voice controls. On phones, verify map-first ordering and reachable controls.
6. `/LostAndFound`, `/LostAndFound/Create`, `/LostAndFound/Details/<own-report-id>`, `/LostAndFound/Edit/<own-report-id>`: inspect privacy, statuses, images and form validation. Open delete confirmation and cancel with Escape; only confirm a disposable test report.
7. With the appropriate Admin role, review `/Admin`, `/Admin/Campus`, `/Admin/Campus/BuildingDetails/<existing-building-id>`, `/Admin/Campus/EditBuilding/<existing-building-id>`, `/Admin/CampusDirectory?buildingId=<existing-building-id>`, and the existing `/Admin/CampusDelete/Confirm?kind=Building&id=<existing-building-id>` confirmation route. Inspect entrance editing without altering verified route data for appearance.
8. Review `/Admin/LostAndFound`, `/Admin/LostAndFound/Details/<existing-report-id>`, `/Admin/LostAndFound/Setup`, `/Admin/Users` and `/Admin/Users/Create` with authorized roles. Verify normal students cannot access these pages.
9. Repeat EN/LTR and AR/RTL, light/dark, widths 390/768/1024/1280/1440/1920. Verify language/theme persistence after refresh, account hover/click/outside/Escape and secure logout. Check browser console and horizontal scrolling.

## Changed-file inventory

- `UniSphere/Areas/Admin/Views/Campus/BuildingDetails.cshtml`
- `UniSphere/Areas/Admin/Views/Campus/BuildingForm.cshtml`
- `UniSphere/Areas/Admin/Views/CampusDelete/Confirm.cshtml`
- `UniSphere/Areas/Admin/Views/CampusDirectory/Index.cshtml`
- `UniSphere/Areas/Admin/Views/LostAndFound/Details.cshtml`
- `UniSphere/Areas/Admin/Views/LostAndFound/Index.cshtml`
- `UniSphere/Areas/Admin/Views/LostAndFound/Setup.cshtml`
- `UniSphere/Areas/Admin/Views/Users/Create.cshtml`
- `UniSphere/Areas/Admin/Views/Users/Index.cshtml`
- `UniSphere/Resources/SharedResource.ar.resx`
- `UniSphere/Resources/SharedResource.resx`
- `UniSphere/Views/Account/AuthNotice.cshtml`
- `UniSphere/Views/Account/ForgotPassword.cshtml`
- `UniSphere/Views/Account/Login.cshtml`
- `UniSphere/Views/Account/Register.cshtml`
- `UniSphere/Views/Account/ResendVerification.cshtml`
- `UniSphere/Views/Account/ResetPassword.cshtml`
- `UniSphere/Views/Account/VerifyEmail.cshtml`
- `UniSphere/Views/Account/VerifyResetCode.cshtml`
- `UniSphere/Views/Account/_AccountIntro.cshtml`
- `UniSphere/Views/Campus/Building.cshtml`
- `UniSphere/Views/Campus/Directory.cshtml`
- `UniSphere/Views/Campus/Map.cshtml`
- `UniSphere/Views/Campus/Reference.cshtml`
- `UniSphere/Views/Campus/_WalkingPathEditor.cshtml`
- `UniSphere/Views/Home/Index.cshtml`
- `UniSphere/Views/LostAndFound/Details.cshtml`
- `UniSphere/Views/LostAndFound/Form.cshtml`
- `UniSphere/Views/LostAndFound/Index.cshtml`
- `UniSphere/Views/LostAndFound/Review.cshtml`
- `UniSphere/Views/Shared/_Layout.cshtml`
- `UniSphere/Views/Shared/_PreferencesControls.cshtml`
- `UniSphere/tools/header-checks.cjs`
- `UniSphere/tools/header-theme-checks.cjs`
- `UniSphere/wwwroot/css/admin.css`
- `UniSphere/wwwroot/css/campus-directory.css`
- `UniSphere/wwwroot/css/campus-experience.css`
- `UniSphere/wwwroot/css/home.css`
- `UniSphere/wwwroot/css/lost-and-found.css`
- `UniSphere/wwwroot/css/navigator.css`
- `UniSphere/wwwroot/css/theme.css`
- `UniSphere/wwwroot/css/ui.css`
- `UniSphere/wwwroot/js/account-password.js`
- `UniSphere/wwwroot/js/preferences.js`
- `UniSphere/wwwroot/js/site.js`
- `Views/Campus/_BuildingOverview.cshtml`
- `Views/Shared/_DeleteConfirmation.cshtml`
- `tests/UniSphere.CampusChecks/UiRenderChecks.cs`
- `tests/UniSphere.CampusChecks/platform-client-checks.cjs`
- `tests/UniSphere.CampusChecks/preferences-checks.cjs`
- `tests/UniSphere.CampusChecks/redesign-visual-checks.cjs`
- `tools/UI_REFINEMENT_REPORT.md`
- `tools/ui-refinement-checks.cjs`
