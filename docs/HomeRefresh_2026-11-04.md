# Home page refinement — 2026-11-04

The administrator responsibility label is now **مسؤول الصيانة / Maintenance Administrator**. The underlying `MaintenanceAdmin` role and its permissions are unchanged.

The home footer replaces the Services anchor and More links disclosure with four visible navigation links. Maintenance and Lost & Found links respect the signed-in user's administrative responsibility. Privacy remains in the bottom row.

The footer now credits the five project members with the exact names and university numbers supplied by the team, and supervisor **Dr Reem Aldebes**. Credits live in `UniSphere/Models/ProjectTeam.cs` and are rendered with Razor encoding by `_ProjectCredits.cshtml`. University numbers keep left-to-right digit order in both languages. These are public project credits rather than data queried from user accounts.

The hero has one coordinated entrance: the heading and description settle upward over 500 ms, separated by 40 ms, with a gentle photo settle when the image is already loaded. Content is visible before animation and with JavaScript disabled. Reduced motion skips the entrance; hiding or leaving the page cancels active animations. Footer arrows have a small hover response using existing motion tokens. No additional animation dependency is installed.

GitHub references inspected for academic attribution patterns:

- [Campus Find project team](https://github.com/lionel23cedric-jpg/CampusLostFound/blob/main/TEAM.md): a related campus application documents its team, student IDs and supervisor separately.
- [LitLab footer implementation](https://github.com/veyro-lb/litlab/blob/3977f11db97499e9ace7a1492eb24f350f2edcd3/src/main.tsx): an educational project groups creator attribution with visible navigation in its footer.

These references informed the attribution structure; their code, personal details and assets were not copied.

Design follows the existing Bootstrap/Razor styling and palette using `impeccable` and `make-interfaces-feel-better`; `transitions-dev` and `transitions-polish` informed the short reveal and motion timing.

Verification passed: **348** compiled Razor UI checks, **140** focused home checks covering five roles in both languages, and **86** browser checks covering Arabic/English, light/dark, widths 390/768/1440, exact university numbers and reduced motion. Desktop and mobile screenshots were visually reviewed; captures are under `artifacts/home-refresh/`. The design detector reported no findings on the changed UI files.

Verification uses the compiled Razor views and local assets without application initialization or business database writes:

```powershell
dotnet run --project tests/UniSphere.CampusChecks --artifacts-path artifacts/home-refresh-build -- --ui-render
dotnet artifacts/home-refresh-build/bin/UniSphere.CampusChecks/debug/UniSphere.CampusChecks.dll --ui-home
node tests/UniSphere.CampusChecks/home-footer-browser-checks.cjs
```
