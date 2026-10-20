# UniSphere Gmail SMTP and OTP authentication

Current repair/deployment status (2026-10-20): see [REPAIR_REPORT_2026-10-20.md](REPAIR_REPORT_2026-10-20.md). Its results supersede the historical validation counts below. The transportation removal migration was applied to the configured development database after confirming all six obsolete tables were empty; 18 unrelated table row counts were preserved. Gmail TLS was validated; SMTP authentication and inbox delivery have not been verified. No new secret names are required.

## Behavior

As of 2026-10-17, public registration asks for Full Name, unique numeric Student ID, unique valid Email, Password and Confirm Password. It accepts a real entered email address rather than generating StudentId@zu.edu.jo. The earlier university-only policy has been replaced by the explicit updated product request. StudentId is independent of Email/UserName and can remain stable for a future email-change flow.

Students sign in using Student ID or Email. Staff retain their existing Identity username/email login; admin@zu.edu.jo and all existing Admin/SuperAdmin/Driver roles are preserved. Public registration only assigns Student. Wrong-password responses are generic; unknown login identifiers display Account does not exist as explicitly requested; an unverified status is shown only after a correct password and outside lockout.

Registration creates EmailConfirmed=false, sends a six-digit OTP through IEmailSender and opens VerifyEmail. ResendVerification and ForgotPassword accept Student ID or Email and return neutral OTP forms. Recovery and verification always send to the stored email. An existing Student can use a reset OTP on VerifyResetCode, then choose a password on ResetPassword. Opening forms sends nothing.

## Security

- CSPRNG generation (RandomNumberGenerator), exactly six ASCII digits, ten-minute expiry.
- Salted PBKDF2 hashes only, bound to account, email, security stamp and purpose. No plaintext codes in the database or logs.
- Separate EmailVerification and PasswordReset purposes. One challenge per account/purpose; reissue replaces the hash and invalidates pending grants.
- Five failed attempts consume the challenge. Successful validation is one-time-use.
- Serializable transactions, account update locks, rowversion and unique indexes protect concurrent verification/resend/reset.
- One-minute in-process cooldown keyed by resolved account ID, plus persisted issuance cooldown across restarts/instances. Existing IP limits (five requests per fifteen minutes) and antiforgery remain. This shared rate limit can temporarily block a legitimate sequence after repeated attempts; wait for Retry-After.
- Valid reset OTPs produce a 256-bit random reset grant, hashed in the database, valid ten minutes. Protected cookie TempData transfers it to the password form; no URL tokens. Password hashing, validation and reset are handled by Identity. Grants are consumed atomically with successful reset.
- Plain-text and HTML email alternatives are localized English/Arabic, UTF-8 and RTL where appropriate. No OTP, password, email body or full recipient appears in delivery logs.

## SMTP settings

Gmail SMTP remains the delivery provider and the existing User Secrets configuration is reused.

| Setting | Value |
| --- | --- |
| Email:Provider | GmailSmtp |
| Email:FromAddress | unisphere.project1@gmail.com |
| Email:FromName | UniSphere |
| Smtp:Host | smtp.gmail.com |
| Smtp:Port | 587 |
| Smtp:Username | unisphere.project1@gmail.com |
| Smtp:Password | Gmail App Password |
| Smtp:EnableSsl | true (STARTTLS) |

Store secrets in User Secrets or protected environment variables (for example Smtp__Password), never source control. Use an App Password, never the normal Gmail password. SMTP acceptance does not prove inbox delivery. Check recipient inbox/spam/quarantine manually when testing live mail.

Email:PublicBaseUrl is no longer read by authentication. Its old User Secret may remain harmlessly; no unrelated secrets are removed. Neither verification nor password recovery requires localhost/public callback URLs or Cloudflare. Tokens remain inside Identity only; old ConfirmEmail callback routes and link-reset parameters are removed. Previously emailed links must be replaced with a new code request.

## Migration and existing users

Migration 20261017125238_AddStudentIdAndEmailOtpChallenges adds nullable AspNetUsers.StudentId with a filtered unique index and EmailOtpChallenges. It safely extracts unique numeric IDs from legacy university addresses for Student-only accounts. It does not rewrite real email, username, password, roles or unrelated tables, and does not delete accounts. Staff remain nullable. Ambiguous IDs remain null and require review; recovery by stored email still works. Legacy mailboxes must be accessible to their owner. Lost and Found now prefers StudentId and uses legacy email parsing only as fallback.

Apply to an intended database from the application directory using its normal protected configuration:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef database update
```

No database is dropped. Future email change should use a dedicated purpose, verify the new mailbox and Identity APIs, preserve StudentId and invalidate prior challenges/grants. This task prepares that separation; a profile email-change UI is not included.

## Automated validation

From the repository root:

```powershell
dotnet restore UniSphere/UniSphere.csproj
dotnet build tests/UniSphere.CampusChecks
dotnet run --project tests/UniSphere.CampusChecks --no-build -- --email-auth-local
dotnet run --project tests/UniSphere.CampusChecks --no-build -- --otp-migration
dotnet run --project tests/UniSphere.CampusChecks --no-build -- --ui-render
node tests/UniSphere.CampusChecks/platform-browser-checks.cjs
dotnet ef migrations has-pending-model-changes --project UniSphere
dotnet build UniSphere/UniSphere.csproj
```

The OTP/auth suite uses the dedicated retained UniSphereOtpChecks LocalDB database and removes only its own account fixtures. Migration checks use a separate retained timestamped LocalDB database with fabricated legacy/admin records. Neither uses the application database. All email is intercepted by RecordingEmailSender or the SMTP test seam; no real mail is sent. Razor and headless browser checks cover both languages, themes, mobile/desktop, OTP paste including leading zeros and antiforgery.

A separate output/configuration can be used when a running Visual Studio preview locks normal binaries. Stop the old app and rebuild/restart normally before manual testing the new flows.

Historical audit documents refer to older link-based and generated-email behavior; this document describes current authentication.

Password recovery is also available to existing unverified Students; it changes the password without setting EmailConfirmed or signing them in. They must still complete the separate email-verification code before Student login.

## Files changed by the OTP/real-email refactor

- Models/ApplicationUser.cs; Models/EmailOtpChallenge.cs.
- Data/ApplicationDbContext.cs; Data/Migrations/20261017125238_AddStudentIdAndEmailOtpChallenges.cs; its Designer.cs; ApplicationDbContextModelSnapshot.cs.
- Controllers/AccountController.cs; ViewModels/Account/LoginViewModel.cs; RegisterViewModel.cs; StudentEmailViewModel.cs.
- Services/Email/StudentAuthEmailService.cs; EmailDelivery.cs (obsolete PublicBaseUrl option removed); Program.cs (logging comment).
- Views/Account/Login.cshtml; Register.cshtml; VerifyEmail.cshtml; VerifyResetCode.cshtml; ResendVerification.cshtml; ForgotPassword.cshtml; ResetPassword.cshtml; AuthNotice.cshtml; _RecoveryIdentifier.cshtml; _VerificationRecovery.cshtml. Removed obsolete _StudentIdInput.cshtml.
- Services/StudentEmail.cs (legacy parsing only); Controllers/LostAndFoundController.cs; Areas/Admin/Controllers/LostAndFoundController.cs; Areas/Admin/Views/LostAndFound/Details.cshtml; Services/LostAndFound/LostAndFoundWorkflow.cs, so new real-email students use their independent StudentId.
- Resources/SharedResource.resx; SharedResource.ar.resx; wwwroot/css/site.css; appsettings.json (PublicBaseUrl placeholder removed).
- AUTHENTICATION_UPDATE.md; docs/EMAIL_AUTH_SETUP.md.
- tests/UniSphere.CampusChecks/EmailAuthChecks.cs; StudentAuthTestSupport.cs; Program.cs; RegistrationAuditChecks.cs; PlatformAuditChecks.cs; UiRenderChecks.cs; platform-browser-checks.cjs.

Existing unrelated workspace changes were preserved. Gmail SMTP configuration and all User Secrets were left intact by this refactor. No SendGrid dependency was introduced.

## Validation and deployment status

Restore and the normal dotnet build succeeded with zero warnings/errors. EF reports no pending model changes. The full migration chain and six legacy-backfill/Admin-preservation checks passed in isolated LocalDB databases. Razor: 302 passed. Browser: 574 passed across RTL/LTR, dark/light, desktop/mobile. Registration/Lost-and-Found rollback audit and platform audit passed. OTP/Identity/security test results are recorded in the final task report. No real email was sent by automated tests.

The configured external SQL database has exactly this migration pending. A read-only compatibility audit found four Student-only accounts, zero invalid email formats, zero unknown legacy IDs and zero collision groups. The main Admin exists and no account/role data was changed. These checks establish format/compatibility only, not mailbox deliverability.

Deployment completed on 2026-10-17 after the user explicitly approved applying this migration to the configured external SQL database. The initial connection attempt failed before any database mutation; retry succeeded. The single pending migration was applied. User and role-assignment counts are unchanged, the main Admin is preserved, all four legacy Student IDs were populated, and no Student-only account requires ID review. The database is up to date. No accounts were deleted and no real email was sent by this migration.

Latest UX update: successful one-time email OTP confirmation automatically signs in an eligible Student and redirects to Home. Existing accounts use password login without a new code. Lockout and existing two-factor settings are respected. Registration carries a safe delivery-failure flag to the OTP page so SMTP failure is visible; unknown-account recovery responses remain neutral. No schema migration is needed for this UX update.
