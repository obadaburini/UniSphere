# Admin dashboard and shared UI updates

The dashboard now keeps Lost & Found records and maintenance records in separate sections. Both lists read persisted records from their own EF Core tables, sort by creation time and ID descending, and open the corresponding admin details action. The old dashboard mixed both types in “Latest reports” and showed recipient notifications in the adjacent panel.

| Area | Before | After |
| --- | --- | --- |
| Dashboard | A combined recent reports list and notification panel | “أحدث بلاغات المفقودات والموجودات” and “آخر بلاغات الصيانة”, each with its own empty state and details links |
| Header | The admin layout overrode the shared floating header with a full-width opaque bar, bell, and count badge | Admin pages use the same rounded translucent header as Home; the bell and badge are removed from the header |
| Maintenance details | Stacked information, photos, timeline and an add-note form | Report information and status update share the first row; the timeline follows; photos only appear when attached; the note form is removed |
| Profile | Password change appeared below the large profile card | A clear password action appears at the top of the profile content, below a compact identity strip |

The database tables, maintenance notification controller and notification history remain intact. Existing maintenance notes still appear in the report timeline. There was no `cursor: none` rule or JavaScript cursor-hiding behavior in the first-party UI. The natural cursor remains visible.

Changed code: `Areas/Admin/Controllers/DashboardController.cs`, `ViewModels/Admin/AdminDashboardViewModel.cs`, `Areas/Admin/Views/Dashboard/Index.cshtml`, `Areas/Admin/Views/Maintenance/Details.cshtml`, `Views/Shared/_MaintenanceReportDetails.cshtml`, `Views/Account/Profile.cshtml`, `Views/Shared/_Layout.cshtml`, `wwwroot/css/{admin,header,maintenance,profile}.css`, and both `Resources/SharedResource*.resx` files. Browser verification lives in `work/validation/dashboard-separation-browser.cjs` and its disposable fixture in `tests/UniSphere.LostAndFoundChecks/Program.cs`.

The existing Lost & Found schema stores found items and found university cards only. It has no separate lost-item entity. The dashboard displays every record in `LostAndFoundItems`; a true lost-item scenario needs a data-model feature before it can be tested or displayed.

## Screenshots

The before capture is the committed dashboard snapshot. The after captures use the updated Razor pages and a disposable test database, with data stored in the fixture database rather than injected into the HTML.

| View | Before | After |
| --- | --- | --- |
| Admin dashboard / header, light desktop | [Before](../UniSphere/work/validation/dashboard-v2-screenshots/desktop-ar-light.png) | [After](../UniSphere/work/validation/dashboard-separation-screenshots/after-dashboard-1440-light.png) |
| Admin dashboard / header, dark desktop | [Before](../UniSphere/work/validation/dashboard-v2-screenshots/desktop-ar-dark.png) | [After](../UniSphere/work/validation/dashboard-separation-screenshots/after-dashboard-1440-dark.png) |
| Admin dashboard / header, light mobile | [Before](../UniSphere/work/validation/dashboard-v2-screenshots/mobile-ar-light.png) | [After](../UniSphere/work/validation/dashboard-separation-screenshots/after-dashboard-390-light.png) |
| Admin dashboard / header, dark mobile | [Before](../UniSphere/work/validation/dashboard-v2-screenshots/mobile-ar-dark.png) | [After](../UniSphere/work/validation/dashboard-separation-screenshots/after-dashboard-390-dark.png) |

[Maintenance details after](../UniSphere/work/validation/dashboard-separation-screenshots/after-maintenance-details.png) · [Profile after](../UniSphere/work/validation/dashboard-separation-screenshots/after-profile.png)

The UI pass kept the project's Bootstrap and CSS token system. [Tabler](https://github.com/tabler/tabler) was reviewed as a GitHub reference for compact responsive admin list patterns; no third-party template code was copied.
