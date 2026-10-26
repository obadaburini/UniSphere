# UniSphere header refinement — 26 October 2026

Implemented locally. No commit or push was made. The supplied attachment contained the written specification; no reference image was available, so visual decisions follow that specification and the existing UniSphere tokens.

## Files changed

- `Views/Shared/_Layout.cshtml`: compact avatar, authenticated user name/email inside the card, stylesheet/script inclusion, existing role-specific Admin link and POST logout preserved.
- `Views/Shared/_PreferencesControls.cshtml`: one theme icon, translated next-theme labels, one globe icon submit button that switches to the other language.
- `wwwroot/js/preferences.js`: updates the single icon, accessible action label and title whenever the existing theme logic applies a theme.
- `wwwroot/css/header.css`: shared compact control dimensions, semantic theme colors, single square language control, account/Campus dropdown styling, focus states, responsive RTL/LTR positioning and reduced-motion support.
- `wwwroot/js/header.js`: desktop pointer hover and 180 ms delayed close around the existing Bootstrap dropdown.
- `tools/header-checks.cjs`: isolated Chrome tests using actual rendered Razor output.
- `tools/header-theme-checks.cjs`: clock-boundary, persistence, storage and accessible theme checks.
- `../tests/UniSphere.CampusChecks/UiRenderChecks.cs`: read-only user manager fixture for account display without a database.
- `../tests/UniSphere.CampusPathChecks/Program.cs` and `SectionRoutingPreview.cs`: register Identity services required by the real shared layout in isolated test hosts.
- This report.

## Behavior

The theme button shows a sun in light mode and a moon in dark mode. It uses neutral/blue theme colors. The existing `theme-init.js`, `unisphere-theme` storage key, clock selection (06:00 inclusive through 18:00 exclusive), minute refresh and storage-event behavior remain intact. Manual selection overrides the clock and survives refresh/navigation.

The language switch is one real POST button to the existing Culture controller, with antiforgery protection, return URL and localization cookie preserved. The globe icon stays visible; English submits ar and Arabic submits en. The label/title describe the destination language. The button is 44 px square on desktop and mobile, matching the theme and account controls. The document direction still comes from the active culture.

The account button no longer exposes the email in the header. The card reads `ApplicationUser.FullName` and `Email` through Identity, falling back to the authenticated identity name when necessary. No production user details are hard-coded. Admin access retains its existing role checks and destinations; students do not receive the Admin link. Profile/Settings are omitted because no such existing pages were found. Logout retains the existing POST form and antiforgery token.

Bootstrap still handles click/tap toggling, outside clicks, Escape and arrow-key interaction. Desktop hover opens the same dropdown; leaving the button and card closes it after 180 ms. Entering the card cancels that delay. Focus leaving the account area closes it. Controls have visible keyboard focus; the avatar exposes its expanded state and controlled card, and the theme label describes the next action.

The existing XL collapse pattern is preserved. Controls are 40 px tall on desktop and 44 px on small screens. The collapsed account card aligns to the account navigation row, with mirrored RTL positioning and a viewport width limit.

## Validation completed

- Full solution build: **passed, 0 warnings, 0 errors**.
- Existing Campus checks: **235 passed**.
- Existing Razor UI checks: **291 passed**, including role visibility, anonymous authentication layout, secure logout markup, real Culture POST/cookie/antiforgery checks and English/Arabic direction.
- Existing Lost & Found checks: **531 passed** on a disposable LocalDB database.
- Existing CampusPath checks: **276 passed** using `--isolated-localdb` (fixtures rolled back).
- Header theme checks: **24 passed**, including 05:00/06:00/17:00/18:00 boundaries, automatic transitions, manual persistence, blocked storage and storage events.
- Chrome header checks: **341 passed** across EN/AR, light/dark and widths 1920, 1440, 1280, 1024, 768, 390 and 320. Checked overflow, identity, card bounds, toggling, outside click, Escape, Campus dropdown, single theme icon and refresh persistence; desktop Admin hover, moving into the card, delayed close and no JavaScript exceptions.
- Screenshots visually inspected: desktop light, desktop dark and Arabic mobile.
- JavaScript syntax and `git diff --check`: passed.

Browser fixtures use the actual compiled views and isolated sample principals; they do not log into real accounts. Language POST behavior is exercised by the existing Razor test host; the static Chrome fixture does not implement authentication or culture endpoints.

## Remaining live-environment verification

Application startup was attempted both inside and outside the sandbox. With LocalDB access enabled, startup reached the existing initializer but failed with SQL Server error **207** (a column/schema mismatch). No migrations or schema repairs were applied as part of this header task. Real account login/OTP, secure logout submission and the live Admin destination therefore remain unverified against the development database.

After the development database is brought to the expected schema through the project's normal workflow:

1. Run `dotnet run --project UniSphere.csproj`; open the URL printed by ASP.NET.
2. Sign in as an Admin. Confirm the compact Admin link reaches its existing dashboard/management destination. Hover the avatar, move into the card, then leave; verify delayed closure. Click twice, click outside, and press Escape. Check the actual full name/email. Tab to the avatar and activate it with Enter/Space; tab to Sign out and check visible focus.
3. Click the theme button in both directions; confirm one sun/moon icon, correct accessible next-action label and persistence after reload and navigating to Campus/Lost & Found.
4. Click AR, confirm translated labels and RTL throughout the page; click EN and confirm LTR. Verify the single globe button offers the opposite language in its accessible label, destination/query preservation and form/validation direction.
5. Open Campus and both existing destinations. Confirm the active Home/Campus/Lost & Found styling and dropdown usability.
6. Submit Sign out and confirm the session ends. Sign in as a Student and repeat account interactions; verify no Admin link. Confirm anonymous Login/Register keep functional preferences.
7. Repeat light/dark at 1920, 1440, 1280, 1024, 768, 390 and 320 px. Expand the existing mobile navbar, tap the avatar twice and outside it, and verify the card stays within the viewport. Check console errors and horizontal scrolling.
8. For a manual automatic-theme check, remove only `unisphere-theme` from local storage and reload; expect light at local hours 06–17 and dark at 18–05. The deterministic script covers the boundaries without changing the machine clock.

To reproduce isolated checks, run `node tools/header-theme-checks.cjs`. From the solution directory run `dotnet run --project tests/UniSphere.CampusChecks -- --ui-render`, then from the application directory run `node tools/header-checks.cjs` (requires installed Chrome and permission for local browser debugging).
