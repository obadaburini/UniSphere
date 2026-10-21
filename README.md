# UniSphere

A bilingual campus services platform for Zarqa University, built with ASP.NET Core MVC. The current application combines student accounts, a campus directory and navigator, and Lost & Found workflows with dedicated administration tools.

## Overview

UniSphere is an active graduation project. Razor views render the interface, controllers handle requests, and application services implement authentication, campus routing, storage, and university-card reading. Entity Framework Core stores application and Identity data in SQL Server.

## Screenshots

Real local captures of the current application. These public pages and empty registration form contain no private account data. The capture database was isolated from the normal application database; its routing graph was not populated.

| Campus Directory | Campus Navigator |
| --- | --- |
| ![Campus buildings and directory](docs/screenshots/campus-directory.png) | ![Campus map and navigation controls](docs/screenshots/campus-navigator.png) |

![Student registration and account activation entry](docs/screenshots/register.png)

## Current modules

- **Accounts:** student registration, email verification, sign-in, activation of existing unverified accounts, password recovery, and role-based administration.
- **Campus Directory:** searchable buildings and services with photographs and bilingual information.
- **Campus Navigator:** Leaflet map, building entrances, room guidance, and walking routes over the saved campus node/edge graph. Administrators can maintain paths. A straight-line fallback is an estimate, not a verified walking route.
- **Lost & Found:** reporting and managing lost/found items, university-card reading, image storage, and administrative review.
- **Administration:** SuperAdmin, CampusAdmin, and LostFoundAdmin permissions alongside student access.

The interface supports Arabic/English, RTL/LTR layouts, responsive pages, and light/dark themes.

## Authentication

Email verification and password recovery use separate six-digit OTP purposes. Codes expire after ten minutes, are stored as hashes, and are limited to five failed attempts. Resending is subject to cooldown and request limits. Password recovery grants are separate from email verification; successful verification must not be treated as a general password-reset permission. Outbound delivery requires working SMTP configuration.

## Technology and structure

| Area | Implementation |
| --- | --- |
| Server | C#, ASP.NET Core MVC, .NET 8 |
| Data | EF Core SQL Server, ASP.NET Core Identity, migrations |
| Interface | Razor, Bootstrap, JavaScript, bilingual resources |
| Maps | Leaflet and application campus graph/path services |
| Uploads | Azure Blob Storage with Azure Identity |
| Card reading | Azure Document Intelligence HTTP integration, ImageSharp |
| Email | Configurable SMTP sender |

```text
UniSphere/
  Controllers/       HTTP actions and access control
  Data/              EF Core context and persistence configuration
  Models/            Application entities
  Services/          Email, OTP, campus paths, storage, and card reading
  Views/             Razor UI
  Resources/         Localized strings
  Data/Migrations/   SQL Server migration history
  wwwroot/           Styles, scripts, and campus photographs
tests/               Executable application checks
docs/                Module documentation and screenshots
```

## Getting started

Install a .NET SDK that supports the .NET 8 target, SQL Server or SQL Server LocalDB, and the repository's local EF tool. Run commands from the solution root:

```powershell
dotnet restore UniSphere.sln
dotnet tool restore
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "YOUR_LOCAL_SQL_SERVER_CONNECTION" --project UniSphere
dotnet user-secrets set "AdminSeed:Password" "YOUR_NEW_STRONG_PASSWORD" --project UniSphere
dotnet user-secrets set "AdminSeed:FullName" "Local Administrator" --project UniSphere
dotnet ef database update --project UniSphere
dotnet run --project UniSphere --launch-profile https
```

Use a disposable local database for experiments. Review pending migrations before applying them to an existing database. The HTTPS launch profile uses `https://localhost:7261`; trust the local development certificate if needed. Never commit database passwords, SMTP passwords, OCR keys, or Azure tokens.

## Configuration

Configure secrets through user-secrets or environment variables; use double underscores for environment-variable nesting.

| Setting | Purpose |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | SQL Server application/Identity database |
| `AdminSeed:Password`, `AdminSeed:FullName` | Initial administrator setup |
| `AdminSeed:Email` | Optional lookup of an existing administrator during reconciliation; it does not select a new administrator address |
| `Email:Provider`, `Email:FromAddress`, `Email:FromName` | Sender selection and identity |
| `Smtp:Host`, `Port`, `Username`, `Password`, `EnableSsl` | SMTP connection; keys belong under `Smtp` |
| `BlobStorage:ServiceUri`, `BlobStorage:ContainerName` | Blob service and private image container |
| `AzureBlobStorage:AccountName`, `AzureBlobStorage:ContainerName` | Supported storage configuration fallback |
| `UniversityCardReader:Endpoint`, `ApiKey`, `ModelId` | Document Intelligence card-reading configuration |

Blob access uses `DefaultAzureCredential`; configure a suitable local Azure identity and storage permissions. Launch profiles may select Azure CLI credentials. Missing cloud configuration prevents the corresponding upload/card-reading features from working; the screenshots do not demonstrate live cloud operations.

See [email setup](docs/EMAIL_AUTH_SETUP.md), [campus navigation](docs/CampusNavigation.md), and [Lost & Found storage](docs/LostAndFoundBlobStorage.md). Module documents can describe earlier stages; source code defines the current behavior.

## Validation and status

The application was run locally against a separate LocalDB database for the portfolio captures. Registration, public directory, and map pages rendered. The solution built with zero warnings/errors; 494 campus checks and 181 path checks passed using explicitly isolated LocalDB databases. Authenticated live workflows, email delivery, Azure uploads, and OCR require their own configured integration checks.

```powershell
dotnet build UniSphere.sln
dotnet run --project tests/UniSphere.CampusChecks -- --isolated-localdb
dotnet run --project tests/UniSphere.CampusPathChecks -- --isolated-localdb
dotnet run --project tests/UniSphere.LostAndFoundChecks
```

These check projects are console executables, rather than a conventional `dotnet test` suite. Use the explicit isolated flags shown for campus checks: their default modes can use configured data. LostAndFoundChecks creates a uniquely named test database; set `UNISPHERE_CHECK_CONNECTION` to a dedicated local test server before running it. Do not target a shared database server. UniSphere remains under active development; public screenshots do not constitute production readiness or an end-to-end service audit.
