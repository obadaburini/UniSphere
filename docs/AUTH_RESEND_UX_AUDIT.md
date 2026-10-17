# Authentication resend UX

Login retains Sign In, Forgot Password and Create Student Account; its global verification resend link is removed. Register offers a small secondary verification resend link above the existing Sign In footer. Forgot Password offers only its reset submission and Back to Sign In navigation.

Check Email and Verification Requested offer a secondary link to the existing ResendVerification form. Reset Requested and invalid reset notices offer a secondary link to the existing ForgotPassword form. These links require Student ID entry and explicit form submission; viewing a notice never sends email. Check Email now presents the same neutral message regardless of the registration email delivery outcome.

Changed files for this task:

- UniSphere/Views/Account/Login.cshtml
- UniSphere/Views/Account/Register.cshtml
- UniSphere/Views/Account/ForgotPassword.cshtml
- UniSphere/Views/Account/AuthNotice.cshtml
- UniSphere/Controllers/AccountController.cs
- UniSphere/Resources/SharedResource.resx
- UniSphere/Resources/SharedResource.ar.resx
- tests/UniSphere.CampusChecks/EmailAuthChecks.cs
- tests/UniSphere.CampusChecks/UiRenderChecks.cs
- tests/UniSphere.CampusChecks/platform-browser-checks.cjs
- docs/AUTH_RESEND_UX_AUDIT.md

Validation:

- Application build: 0 errors, 0 warnings.
- Local authentication: 87 checks passed; retained LocalDB fixtures rolled back, no real emails sent. Includes verification/reset tokens, cooldowns, rate-limit attributes, antiforgery, legacy domain behavior and delivery-neutral notices.
- Real compiled Razor: 284 checks passed, English and Arabic, including contextual retry links and localized labels.
- Headless Chrome: 446 checks passed, English/Arabic, light/dark, 1440px/390px, including retry navigation, responsive layouts, password controls and theme persistence.
- git diff --check passed (existing Windows line-ending notices only).
- Restored previews respond HTTP 200 on ports 5188 and 5144.

No migration or schema change. This task does not change SendGrid configuration, email-domain behavior, outgoing-email implementation, Identity tokens, rate limiting or cooldown implementation.
