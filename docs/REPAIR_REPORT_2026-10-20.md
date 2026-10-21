# UniSphere repair report — 2026-10-20

Application repairs, transportation schema removal, build, startup and the listed regression suites were verified. The later SMTP follow-up below confirms Gmail authentication and server acceptance of a self-addressed test; inbox delivery remains unverified. No secret values were printed or changed.

The later live probe found that `smtp.gmail.com:587` accepted TCP but sent no SMTP greeting within 25 seconds. Port 465 completed TLS with certificate validation and returned a greeting in under a second. The sender now uses MailKit with `SslOnConnect` on 465 (or required `StartTls` on 587), and the development User Secret port was changed to 465. Gmail authentication succeeded and accepted one harmless self-addressed test message. Inbox arrival is still unverified. The earlier 587-only findings below are historical and superseded by this follow-up. No migration was run for the follow-up.

Follow-up after the user's OTP screenshot: identified and fixed an additional client-validation root cause that the original server-only OTP checks missed. The .NET-only `\A`/`\z` anchors were emitted to jQuery Validation, rejecting correct six-digit input before POST. Replaced them with JavaScript-compatible anchors plus an exact six-character length constraint. Headless Chrome now reproduces the old failure and passes the corrected forms in both languages. Added explicit Activate account links on Login/Register and a prefilled activation action for an existing unverified email. The two reported build errors were MSB3027/MSB3021 caused by the previously started preview locking UniSphere.exe; that preview was stopped, and the solution builds cleanly. It was left stopped so the IDE can rebuild normally.

1. **Registration email delivery root cause and limits**

   The original registration already awaited the common SMTP sender and persisted/committed its challenge before sending. No evidence supported an unawaited send, plaintext database OTP, wrong purpose, or integer parsing defect. Registration also already carried an initial delivery-failure flag. The actual cause of an initial Gmail message failing to arrive cannot be established without SMTP authentication/delivery evidence; it must not be described as fixed merely because mocked delivery passes.

   Confirmed application defects affected recovery: resend discarded the sender's Boolean result, then displayed wording claiming submission; the process cooldown was shared with password recovery; and all authentication operations shared the same IP rate-limit bucket. Delivery failures and throttling could therefore be hidden, and one flow could prevent another flow from sending or accepting a request. These defects were repaired. Failure pages give localized recovery guidance and permit requesting another code after the cooldown. SMTP configuration now rejects implicit-TLS port 465, which System.Net.Mail.SmtpClient does not support, and transport failures log a safe status category without server response text.

2. **Correct email-verification code rejection root cause**

   The screenshot's “Enter the 6-digit code” error was caused by `EmailOtpViewModel` using `\A[0-9]{6}\z`. Those anchors are valid in .NET but incompatible with JavaScript regex validation. This affected both verification and password-reset forms and prevented valid codes from being submitted. Browser regression tests now exercise the actual rendered forms and bundled jQuery/unobtrusive validators, including successful submit validation without contacting the real authentication backend. The following security-stamp issue was a separate server-side defect.

   The original hash input included the mutable Identity SecurityStamp. Password recovery rotates that stamp. Consequently an unchanged, unexpired verification code could fail its hash check after password recovery. A regression test reproduces that precise failure using the original binding, then proves the repaired verification code survives the same password reset.

   New verification hashes bind to user ID, normalized email and purpose independently of password changes. Password-reset hashes continue to bind to the security stamp. Matching v1 challenges remain supported during their original lifetime. An already-issued v1 verification code whose stamp changed before this deployment needs a resend; its old hash cannot be reconstructed.

   Account rows are refreshed under the SQL account lock before issuance/validation. Tests verify normalized email lookup, leading zeros, expiry, attempt limits, replacement, persistence before sending, restart durability and one-time use across concurrent independent contexts. This identifies a reproducible rejection cause; it does not establish that every previously reported rejection had that cause.

3. **Forgot Password delivery root cause and limits**

   Verification resend and ForgotPassword used the same resolved-account cooldown key. Requesting one could silently suppress the other for a minute. ForgotPassword ignored both throttling and sender failure and redirected to a page claiming delivery submission. A controller regression now proves both purposes can send consecutively on the same account, and that failed delivery does not claim success. Cooldowns include purpose; HTTP limits include action. Both flows still share StudentAuthEmailService and IEmailSender/SmtpEmailSender. Gmail credential acceptance and actual mailbox arrival remain unverified.

4. **Authentication files changed**

   `UniSphere/Controllers/AccountController.cs`; `Services/Email/StudentAuthEmailService.cs`; `Services/Email/EmailDelivery.cs`; new `Services/Email/EmailOtpGenerator.cs`; `Program.cs`; `Services/StudentAuthentication.cs`; `Views/Account/VerifyEmail.cshtml`; `Views/Account/VerifyResetCode.cshtml`; `Views/Account/Register.cshtml`; both `Resources/SharedResource*.resx`; authentication documentation. Cleanup commands' known Identity foreign-key lists now include EmailOtpChallenges. No Identity token provider required internally was removed.

   OTPs remain six-character numeric strings generated cryptographically, salted/hashed before storage, valid for ten UTC minutes, single-use and limited to five incorrect attempts. Each user/purpose has one unique durable row. Resend replaces only its own purpose. Reset grants remain hashed, expiring and one-time; passwords are changed through Identity APIs.

5. **Transportation files removed/changed**

   Removed 50 tracked files: the five Buses/BusRoutes/Stations/Drivers/Trips controllers; all eight files in `Models/Transportation`; all five files in `ViewModels/Transportation`; `Services/ApplicationFeatureOptions.cs` containing the flag and middleware; and all 31 Razor files under `Views/Buses`, `Views/BusRoutes`, `Views/Stations`, `Views/Drivers`, `Views/Trips`.

   Changed `Data/ApplicationDbContext.cs`, `Models/ApplicationUser.cs`, `Constants/RoleNames.cs`, `Data/DbInitializer.cs`, both account-cleanup utilities, `Program.cs`, `appsettings.json`, admin Dashboard controller/view/viewmodel, shared layout, Home and Register views, both localization resources, and exclusive selectors in `wwwroot/css/site.css`/`ui.css`. Removed navigation, dashboard queries, DI/options/middleware, Driver authorization references, feature flag, obsolete registration copy and bus-specific translations/styles. Shared CSS rules were retained. Campus controllers, directory/navigation services and graph entities were retained.

6. **Database objects removed**

   Six tables and all their columns were removed:

   | Table | Removed columns |
   |---|---|
   | Buses | Id, BusNumber, Capacity, PlateNumber, Status |
   | BusRoutes | Id, Description, IsActive, Name |
   | DriverProfiles | Id, ApplicationUserId, IsActive, LicenseNumber, PhoneNumber |
   | RouteStations | BusRouteId, StationId, StopOrder |
   | Stations | Id, Description, IsActive, Latitude, Longitude, Name |
   | Trips | Id, BusId, BusRouteId, DriverProfileId, CreatedAt, DepartureDateTime, ExpectedArrivalDateTime, Notes, Status |

   Removed foreign keys: `FK_DriverProfiles_AspNetUsers_ApplicationUserId`; `FK_RouteStations_BusRoutes_BusRouteId`; `FK_RouteStations_Stations_StationId`; `FK_Trips_Buses_BusId`; `FK_Trips_BusRoutes_BusRouteId`; `FK_Trips_DriverProfiles_DriverProfileId`. Dropping the tables also removed their six primary keys and seven secondary indexes. No column on an active table was removed.

7. **New migration**

   `20261020041050_RemoveTransportationModule`, its Designer, and the updated model snapshot. Historical migrations were preserved. Reviewable generated SQL: [RemoveTransportationModule.sql](RemoveTransportationModule.sql). Down restores schema only, not any deleted historical rows.

8. **Migration application and live schema verification**

   **Applied successfully to the configured development SQL Server database.** All six obsolete tables were inspected and had zero rows. All six related foreign keys originated in those tables; no campus or other active table depended on them. The deployment helper refused nonempty obsolete tables, unrelated dependencies or any other pending migration. All **18 unrelated table row counts were unchanged** immediately after application. No database was dropped or recreated.

   Final live inspection: no pending migrations, zero obsolete tables, zero foreign keys referencing them. AspNetUsers, EmailOtpChallenges, Buildings, CampusEntrances, CampusNodes, CampusEdges and LostAndFoundItems remain present. Campus walking paths are represented by the retained graph; they were not mistaken for bus routes/stations.

9. **Tests added/updated**

   Added `OtpRegressionChecks.cs`, `TransportationMigrationChecks.cs`, and opt-in `DevelopmentValidationChecks.cs`. Extended `EmailAuthChecks.cs`, updated obsolete module assertions in Campus/RealCampus/UI checks, and kept historical migration assertions scoped to their own historical versions. Updated LostAndFound uploader migration fixtures to work before StudentId exists and then apply the complete migration chain. Corrected legacy test fixtures: a PNG that failed decoding, an image left in fake blob storage, and stale sorting/admin-email expectations to match existing explicit newest-sort and primary-admin contracts. Production Lost & Found controllers, services and views were not changed.

   The two campus check projects are now included in UniSphere.sln, so solution builds compile all three regression projects. These projects are executable assertion suites; `dotnet test` alone would not execute them.

10. **Exact final test results**

   | Command (from repository root) | Result |
   |---|---|
   | `dotnet run --project tests/UniSphere.CampusChecks --no-build -- --email-auth-local` | 166 passed, 0 failed |
   | `dotnet run --project tests/UniSphere.CampusChecks --no-build -- --isolated-localdb` | 494 passed, 0 failed |
   | `dotnet run --project tests/UniSphere.CampusPathChecks --no-build -- --isolated-localdb` | 181 passed, 0 failed |
   | `dotnet run --project tests/UniSphere.CampusChecks --no-build -- --ui-render` | 283 passed, 0 failed |
   | `node tests/UniSphere.CampusChecks/otp-browser-checks.cjs` (after UI render) | 48 passed, 0 failed |
   | `dotnet run --project tests/UniSphere.CampusChecks --no-build -- --transportation-migration` | 9 passed, 0 failed |
   | `dotnet run --project tests/UniSphere.CampusChecks --no-build -- --otp-migration` | 6 passed, 0 failed |
   | `dotnet run --project tests/UniSphere.LostAndFoundChecks --no-build` | 511 passed, 0 failed |

   Listed suite totals: **1,698 passing checks**. Initial runs exposed outdated fixtures/assertions, which were corrected and re-run successfully. The targeted browser suite runs actual headless Chrome against rendered fixture forms and reproduces the original validation-anchor defect; it never sends real email or contacts the actual authentication backend.

11. **Restore/build result**

   Final `dotnet restore UniSphere.sln`: all projects up to date, success. Final `dotnet build UniSphere.sln --no-restore`: success, **0 warnings, 0 errors**. `dotnet ef migrations has-pending-model-changes --project UniSphere --no-build`: no model changes. Final diff whitespace check passed. A build attempted while the preview app held its executable briefly retried file copies; the subsequent stopped-app build was clean.

12. **Application startup result**

   The real application started successfully using the existing Development configuration **after the live migration**. No startup exceptions. Local smoke checks: `/`, `/Campus/Directory`, `/Campus/Map`, `/Account/Register`, `/Account/ForgotPassword` returned 200. `/Buses`, `/BusRoutes`, `/Stations`, `/Trips`, `/Drivers` returned 404. Preview address: `http://127.0.0.1:5276`. An HTTP-only preview can emit the existing HTTPS-port warning; the normal launch profile supplies development HTTPS.

13. **Required configuration names, never values**

   `ConnectionStrings:DefaultConnection`; `Email:Provider`; `Email:FromAddress`; `Email:FromName`; `Smtp:Host`; `Smtp:Port`; `Smtp:Username`; `Smtp:Password`; `Smtp:EnableSsl`. All were present in the loaded development configuration; **no missing or new names were found**. `AdminSeed:Password` and `AdminSeed:FullName` are needed when creating an administrator in a fresh database, not to replace the existing one. Secrets were neither printed nor modified.

   Connection validation: Gmail TCP, STARTTLS and certificate negotiation succeeded using the loaded configuration, without transmitting credentials or sending email. Automated approval review rejected the optional credential-authentication probe because it would transmit stored SMTP credentials to Gmail. That probe was not executed or bypassed. This result does **not** prove credential acceptance, SMTP message acceptance, spam placement or inbox delivery.

14. **Obsolete link authentication status**

   Repository search found no active PublicBaseUrl/Cloudflare/link-verification/link-reset implementation or settings. Removed obsolete link-only localization entries. Internal Identity confirmation/reset token APIs remain necessary and are never emailed. Historical documentation and negative regression assertions may mention old terminology; they do not provide active callbacks. Existing external User Secret values were not deleted or disclosed; obsolete URL values, if any, are not read by authentication.

15. **Remaining transportation references/objects**

   No active bus controllers, models, viewmodels, services, views, feature flag, authorization role constant or current EF entities remain. Live database inspection confirmed all six obsolete tables and associated foreign keys are gone. Historical migrations retain their original transportation schema definitions as required. Negative tests name removed endpoints/tables to prevent reintroduction.

   `CampusCategories` and its two resources still contain the category label `Transportation`: it belongs to the active Campus Directory classification, not a bus module or table. It was deliberately retained to avoid altering campus data/categories. Historical Identity Driver role/membership rows were not deleted; no transportation functionality or authorization rule uses them.

16. **Exact manual end-to-end email checks still required**

   A. Open the running preview at `http://127.0.0.1:5276/Account/Register` (or start the normal development HTTPS profile with `dotnet run --project UniSphere`). Register a new numeric Student ID and an inbox you control with a fresh test password. Do not post credentials or codes into this report/chat. Confirm the app opens Verify Your Email. Check the inbox and spam folder for the newest six-digit UniSphere Verification Code. A displayed sending failure means delivery is not confirmed; wait at least one minute and use Send New Code.

   B. Enter that newest code exactly as six characters within ten minutes, preserving any initial zero. Confirm verification opens Home for an eligible account. Sign out and sign in with the Student ID/email and original test password. A consumed code must not verify again. For resend testing, wait one minute, request a new code, and use only the newest message: the previous code must fail.

   C. Sign out. Open `/Account/ForgotPassword`, enter the same Student ID or email, and submit. Confirm Verify Reset Code opens. The two cooldowns are independent; repeated requests for the same purpose still require a minute.

   D. Check the inbox and spam folder for UniSphere Password Reset Code. Confirm it contains a newly issued six-digit code and no verification/reset URL. If delivery fails, follow the warning and resend after one minute. Use the newest message.

   E. Enter the reset code within ten minutes. Confirm the new-password form opens. The used reset code must not authorize another reset, and a verification-purpose code must not authorize this form.

   F. Enter and confirm a different strong test password. Submit and confirm Password reset complete. Identity password validators remain in effect; a rejected weak password should allow correction while the reset grant remains valid.

   G. Sign in using the new password and confirm Home opens. Sign out and confirm the previous password fails. An unverified account that only resets its password must remain unable to sign in until its separate email verification succeeds.

   Successful local/mocked checks do not replace these inbox tests. The remaining root cause of any real initial-delivery failure requires an actual sending result and mailbox observation; it is not asserted to be resolved in this report.
