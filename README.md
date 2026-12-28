# UniSphere

**Your campus, closer to you.**

A bilingual campus services platform developed as a Computer Science graduation project at Zarqa University. UniSphere brings campus discovery, pedestrian navigation, found-property reporting and facility maintenance into one responsive web application.

![UniSphere student home page](docs/screenshots/student-home.jpg)

## Features

| Module | What it provides |
| --- | --- |
| Campus Directory | Search buildings, colleges, services and room or section codes; browse bilingual details and photographs. |
| Campus Navigator | Interactive Leaflet map, current or manually selected location, walking and step-free routes, estimated distance and duration, and optional voice guidance. |
| Lost & Found | Submit found-item reports with images, search the feed, and review university-card details with optional OCR. |
| Maintenance | Submit facility problems with photos, track status and history, and receive in-app notifications. |
| Accounts | Student registration, email verification, sign-in, profile management and password recovery. |
| Administration | Role-based dashboards and management of campus data, routes, found-property reports, maintenance cases and administrative accounts. |

Arabic and English, RTL/LTR layouts, responsive mobile and desktop pages, and light/dark themes are supported.

## Screenshots

Real screenshots from the documented isolated local run on 7 December 2026. Accounts and reports are synthetic; the route uses a test graph. These are interface demonstrations, not proof of live hosting or cloud-service acceptance.

| Campus Directory | Campus Navigator |
| --- | --- |
| ![Campus directory](docs/screenshots/campus-directory.jpg) | ![Campus walking route](docs/screenshots/campus-route.jpg) |
| **Student registration** | **Lost & Found** |
| ![Registration form](docs/screenshots/student-registration.jpg) | ![Found-property feed](docs/screenshots/found-items.jpg) |
| **Maintenance reports** | **Administration dashboard** |
| ![Maintenance reports](docs/screenshots/maintenance-list.jpg) | ![Admin dashboard](docs/screenshots/admin-dashboard.jpg) |

[Maintenance submission form](docs/screenshots/maintenance-form.jpg) · [All screenshots](docs/screenshots/)

## Technology stack

| Area | Implementation |
| --- | --- |
| Backend | C#, ASP.NET Core MVC, .NET 8 |
| Database | Microsoft SQL Server, Entity Framework Core, migrations |
| Authentication | ASP.NET Core Identity, role-based authorization, email OTP |
| Frontend | Razor, HTML, CSS, JavaScript, Bootstrap |
| Maps and routing | Leaflet, Esri imagery, Dijkstra shortest-path algorithm |
| Email | Configurable SMTP; Gmail SMTP selected in the latest reviewed local release configuration |
| Image storage | Azure Blob Storage for local development; FileSystem in the reviewed SmarterASP.NET release package |
| Card reading | Optional Azure AI Document Intelligence, ImageSharp and OpenCV.js |
| Deployment | IIS / ASP.NET Core Module, SmarterASP.NET release target |

## How navigation works

Campus paths are represented as a graph of nodes and weighted edges. Dijkstra finds the lowest-distance reachable route. A step-free alternative excludes edges marked as stairs. Distance and time are estimates, and real-world accessibility depends on accurate campus data. Browser geolocation and speech synthesis support navigation when available.

## Accounts and storage

Email verification and recovery use separate, time-limited, hashed OTP challenges, with attempt and resend limits. Verification proves control of the registered mailbox, not university enrollment. Microsoft university sign-in is optional. The latest local account-release review also documents sign-in and recovery using student ID, recognized university-address aliases, or registered email; reset codes are sent to the actual registered mailbox. Some of those changes may still need to be pushed from the local source tree.

| Environment | Upload provider |
| --- | --- |
| Local development | Azure Blob Storage (default development fallback, unless overridden) |
| Reviewed SmarterASP.NET release | FileSystem, with private objects under `App_Data/Images` |

SQL Server holds relational data and file references. The local release configuration uses Gmail SMTP for account emails. Azure AI Document Intelligence is independent of image storage and is used only when configured. Earlier Supabase/Brevo options are not the selected release configuration. The reviewed release package and GitHub source are not necessarily identical; live provider overrides and delivery need separate verification.

## Repository structure

```text
UniSphere/
  Controllers/       HTTP endpoints and access control
  Data/              EF Core context, configuration and migrations
  Models/            Application entities
  Services/          Business logic, routing, storage and authentication
  Views/             Razor pages
  Resources/         Localized strings
  wwwroot/           CSS, JavaScript and public assets
tests/               Automated application checks
tools/               Verification scripts
docs/                Technical documentation and screenshots
```

## Getting started

Install the .NET 8 SDK and SQL Server or SQL Server LocalDB. Use a disposable local database and run from the solution root:

```powershell
dotnet restore UniSphere.sln
dotnet tool restore
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "YOUR_LOCAL_SQL_SERVER_CONNECTION" --project UniSphere
dotnet ef database update --project UniSphere
dotnet run --project UniSphere --launch-profile https
```

The local HTTPS launch profile uses `https://localhost:7261`. Review migrations before using an existing database. Configure only the services you need using User Secrets or environment variables. Never commit credentials, database backups, private images or API keys.

| Configuration | Purpose |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | SQL Server database |
| `AdminSeed:Password`, `AdminSeed:FullName` | Authorized local administrator bootstrap |
| `Email:Provider`, `Email:FromAddress`, `Email:FromName` | Sender settings |
| `Smtp:Host`, `Smtp:Port`, `Smtp:Username`, `Smtp:Password`, `Smtp:EnableSsl` | SMTP connection |
| `BlobStorage:ServiceUri`, `BlobStorage:ContainerName` | Azure development storage |
| `UniversityCardReader:Endpoint`, `UniversityCardReader:ApiKey`, `UniversityCardReader:ModelId` | Optional card analysis |
| `ImageStorage:Provider` | Provider selection in the reviewed local release version |

Azure development storage uses `DefaultAzureCredential`; configure the appropriate identity and permissions. For FileSystem deployments, preserve and back up uploaded files and verify host write permissions.

## Verification

```powershell
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File tools\run-verification.ps1
```

The verification runner builds the solution and runs executable checks. Use `-Browser` for browser fixtures and `-Database` only with isolated LocalDB test databases. A valid ImageSharp license is required for a Release build. Do not run database tests on a shared or production database. The December 2026 technical review records local checks and existing account test logs; these are not live operational acceptance.

## Further reading

- [Campus navigation](docs/CampusNavigation.md)
- [Database ERD](docs/DatabaseERD.md)
- [Email configuration](docs/EMAIL_AUTH_SETUP.md)
- [ImageSharp licensing](docs/IMAGESHARP_LICENSE_SETUP.md)
- [Lost & Found storage background](docs/LostAndFoundBlobStorage.md)

Some module documents describe earlier development stages. The actual source and environment configuration determine runtime behavior.

## Project context

Developed by a five-person Computer Science graduation project team at Zarqa University. The active code branch is `develop`.
