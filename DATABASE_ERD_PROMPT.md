# UniSphere Database Schema — ERD Input

Use the following schema to create a complete ERD for **UniSphere**. The application uses **ASP.NET Core Identity**, **Entity Framework Core**, and **SQL Server**. Show primary keys, foreign keys, nullable foreign keys, unique constraints, and relationship cardinalities. Group the diagram into Identity, Campus, Authentication/Storage, Lost & Found, and Maintenance domains.

## 1. Identity and users

### AspNetUsers

- `Id` string(450), PK
- `UserName` string(256), nullable
- `NormalizedUserName` string(256), nullable, unique index
- `Email` string(256), nullable
- `NormalizedEmail` string(256), nullable, indexed
- `EmailConfirmed` bit
- `PasswordHash` string, nullable
- `SecurityStamp` string, nullable
- `ConcurrencyStamp` string, nullable
- `PhoneNumber` string, nullable
- `PhoneNumberConfirmed` bit
- `TwoFactorEnabled` bit
- `LockoutEnd` datetimeoffset, nullable
- `LockoutEnabled` bit
- `AccessFailedCount` int
- `StudentId` string(64), nullable, unique filtered index
- `FullName` string, required
- `ProfileImagePath` string(160), nullable

### AspNetRoles

- `Id` string(450), PK
- `Name` string(256), nullable
- `NormalizedName` string(256), nullable, unique index
- `ConcurrencyStamp` string, nullable

### AspNetUserRoles

- `UserId` string(450), PK part, FK → `AspNetUsers.Id`
- `RoleId` string(450), PK part, FK → `AspNetRoles.Id`
- Composite PK: (`UserId`, `RoleId`)
- Implements many-to-many between users and roles.

### AspNetUserClaims

- `Id` int, PK
- `UserId` string(450), FK → `AspNetUsers.Id`
- `ClaimType` string, nullable
- `ClaimValue` string, nullable

### AspNetRoleClaims

- `Id` int, PK
- `RoleId` string(450), FK → `AspNetRoles.Id`
- `ClaimType` string, nullable
- `ClaimValue` string, nullable

### AspNetUserLogins

- `LoginProvider` string(450), PK part
- `ProviderKey` string(450), PK part
- `ProviderDisplayName` string, nullable
- `UserId` string(450), FK → `AspNetUsers.Id`

### AspNetUserTokens

- `UserId` string(450), PK part, FK → `AspNetUsers.Id`
- `LoginProvider` string(450), PK part
- `Name` string(450), PK part
- `Value` string, nullable

## 2. Campus directory

### Buildings

- `Id` int, PK
- `Name` string(150), required
- `Code` string(30), required, unique
- `Description` string(2000), required
- `Latitude` double, nullable
- `Longitude` double, nullable
- `ImagePath` string(500), nullable
- `IsActive` bit
- `CreatedAt` datetime2
- `ReferenceKey` string(60), nullable, unique when present
- `OfficialNameConfirmed` bit, default true
- `Category` string(40), required, default `Other`
- Constraint: latitude and longitude must either both be null or both be valid coordinates.

### BuildingCodes

- `Id` int, PK
- `BuildingId` int, FK → `Buildings.Id`
- `Value` string(30), required, globally unique
- `IsActive` bit
- `SeedKey` string(80), nullable
- Unique filtered index: (`BuildingId`, `SeedKey`) when `SeedKey` is not null
- Relationship: one building has many additional codes.
- Delete behavior: RESTRICT.

### BuildingContents

- `Id` int, PK
- `BuildingId` int, FK → `Buildings.Id`
- `Name` string(150), required
- `Type` int enum: `Faculty=0`, `College=1`, `Administration=2`, `StudentService=3`, `Facility=4`, `Other=5`
- `IsActive` bit
- `SeedKey` string(80), nullable
- Unique: (`BuildingId`, `Name`)
- Unique filtered: (`BuildingId`, `SeedKey`) when present
- Relationship: one building has many contents.
- Delete behavior: RESTRICT.

### BuildingAliases

- `Id` int, PK
- `BuildingId` int, FK → `Buildings.Id`
- `Name` string(150), required
- `IsActive` bit
- `SeedKey` string(80), nullable
- Unique: (`BuildingId`, `Name`)
- Unique filtered: (`BuildingId`, `SeedKey`) when present
- Relationship: one building has many aliases.
- Delete behavior: RESTRICT.

### CampusSeedExclusions

- `Key` string(160), PK
- Standalone table used to remember intentionally deleted seeded campus records.

## 3. Campus walking graph

### CampusNodes

- `Id` int, PK
- `Latitude` double, required
- `Longitude` double, required
- `IsActive` bit
- `CreatedAt` datetime2
- Constraint: coordinates must be within valid latitude/longitude ranges.

### CampusEdges

- `Id` int, PK
- `StartNodeId` int, FK → `CampusNodes.Id`
- `EndNodeId` int, FK → `CampusNodes.Id`
- `IsStairs` bit, default false
- `DistanceMeters` double, required
- `IsActive` bit
- `CreatedAt` datetime2
- Unique: (`StartNodeId`, `EndNodeId`)
- Constraints: `StartNodeId < EndNodeId`; `DistanceMeters > 0`
- Relationships: each edge belongs to exactly two nodes, one as start and one as end.
- Delete behavior for both node FKs: RESTRICT.

### CampusEntrances

- `Id` int, PK
- `BuildingId` int, FK → `Buildings.Id`
- `Name` string(150), nullable
- `CampusNodeId` int, FK → `CampusNodes.Id`
- `IsActive` bit
- Relationship: one building has many entrances; one node may be referenced by entrances.
- Delete behavior: building CASCADE; node RESTRICT.

### CampusEntranceSections

- `CampusEntranceId` int, PK part, FK → `CampusEntrances.Id`
- `Code` string(30), PK part
- Composite PK: (`CampusEntranceId`, `Code`)
- Relationship: one entrance has many served section codes.
- Delete behavior: CASCADE when the entrance is deleted.

## 4. Authentication and storage support

### EmailOtpChallenges

- `Id` bigint, PK
- `UserId` string(450), FK → `AspNetUsers.Id`
- `Purpose` int enum: `EmailVerification=0`, `PasswordReset=1`
- `DeliveryState` int enum: `LegacyAccepted=0`, `Pending=1`, `Accepted=2`, `Failed=3`
- `CodeHash` string(512), required
- `CreatedAtUtc` datetimeoffset
- `ExpiresAtUtc` datetimeoffset
- `UsedAtUtc` datetimeoffset, nullable
- `FailedAttemptCount` int
- `ResetGrantHash` string(64), nullable
- `ResetGrantExpiresAtUtc` datetimeoffset, nullable
- `Version` rowversion
- Unique: (`UserId`, `Purpose`) — only one active/durable challenge per purpose per user.
- Relationship: one user has many OTP challenges across purposes.
- Delete behavior: CASCADE.

### ImageCleanupJobs

- `Id` bigint, PK
- `ImagePath` string(250), required
- `NotBeforeUtc` datetimeoffset
- `Attempts` int
- `UploadCompleted` bit, default false in EF configuration
- `DeletionClaimed` bit
- Standalone background-job table; no foreign key.

## 5. Lost and Found

### SecurityOffices

- `Id` int, PK
- `Name` string(120), required, unique
- `Latitude` double, nullable
- `Longitude` double, nullable
- `RoomCode` string(60), nullable
- `Faculty` string(150), nullable
- `IsActive` bit
- Constraint: an active office must have valid latitude and longitude; an unlocated office must be inactive.

### LostAndFoundItems

- `Id` int, PK
- `ImagePath` string(160), required
- `Description` string(2000), nullable
- `FoundLocation` string(200), required
- `SecurityOfficeId` int, nullable, FK → `SecurityOffices.Id`
- `UserId` string(450), required, FK → `AspNetUsers.Id`
- `StudentUniversityNumber` string(254), required
- `Status` int enum: `Available=0`, `Delivered=1`
- `IsUniversityCard` bit
- `CardOwnerName` string(200), nullable
- `CardOwnerUniversityNumber` string(9), nullable
- `CardOwnerMajor` string(200), nullable
- `CardOwnerFaculty` string(200), nullable
- `CreatedAt` datetime2
- `UpdatedAt` datetime2, nullable
- `RowVersion` rowversion
- Indexes: (`UserId`, `Status`), `StudentUniversityNumber`, `CardOwnerUniversityNumber`
- Relationships: one user submits many items; one security office receives many items.
- Delete behavior for both foreign keys: RESTRICT.

## 6. Maintenance

### MaintenanceReports

- `Id` int, PK
- `ReporterUserId` string(450), FK → `AspNetUsers.Id`
- `BuildingId` int, FK → `Buildings.Id`
- `Floor` string(60), nullable
- `LocationType` int, nullable enum: `Classroom=1`, `Laboratory=2`, `Corridor=3`, `Restroom=4`, `Office=5`, `Other=6`
- `LocationKey` string(250), nullable; normalized/hash key for similar-report detection
- `SubmissionId` uniqueidentifier, nullable; idempotency key
- `RoomNumber` string(100), nullable
- `Category` int enum: `AirConditioning=1`, `ElectricityLighting=2`, `ClassroomEquipment=3`, `Plumbing=4`, `InternetNetwork=5`, `Other=6`
- `Description` string(2000), required
- `Status` int enum: `Pending=0`, `InProgress=1`, `Resolved=2`
- `CreatedAtUtc` datetime2
- `UpdatedAtUtc` datetime2, nullable
- `ResolvedAtUtc` datetime2, nullable
- `RowVersion` rowversion
- Unique filtered: (`ReporterUserId`, `SubmissionId`) when `SubmissionId` is not null
- Additional indexes: `BuildingId`; (`ReporterUserId`, `CreatedAtUtc`, `Id`); (`Status`, `CreatedAtUtc`, `Id`); (`Category`, `CreatedAtUtc`, `Id`); (`BuildingId`, `Category`, `LocationKey`, `Status`)
- Constraints: valid category/status/location type; `ResolvedAtUtc` is required only when status is Resolved and must be null otherwise.
- Relationships: one user submits many reports; one building has many reports.
- Delete behavior for both FKs: RESTRICT.

### MaintenanceReportPhotos

- `Id` int, PK
- `ReportId` int, nullable, FK → `MaintenanceReports.Id`
- `StorageKey` string(100), required, unique
- `SizeBytes` bigint
- `CreatedAtUtc` datetime2
- `UploadCompleted` bit
- `CleanupClaimed` bit
- `RowVersion` rowversion
- Index: (`ReportId`, `CreatedAtUtc`)
- Relationship: one report has many photos; unattached photo reservations are allowed while upload/cleanup is in progress.
- Delete behavior: RESTRICT.

### MaintenanceReportNotes

- `Id` int, PK
- `ReportId` int, FK → `MaintenanceReports.Id`
- `AuthorUserId` string(450), FK → `AspNetUsers.Id`
- `Content` string(2000), required
- `IsPublic` bit
- `CreatedAtUtc` datetime2
- `RequestId` uniqueidentifier
- Unique: (`ReportId`, `AuthorUserId`, `RequestId`) for idempotent note creation
- Relationships: one report has many notes; one user authors many notes.
- Delete behavior: RESTRICT for both FKs.

### MaintenanceStatusHistory

- `Id` int, PK
- `ReportId` int, FK → `MaintenanceReports.Id`
- `PreviousStatus` int
- `NewStatus` int
- `ChangedByUserId` string(450), FK → `AspNetUsers.Id`
- `ChangedAtUtc` datetime2
- Index: (`ReportId`, `ChangedAtUtc`)
- Constraint: both statuses must be valid and different.
- Relationships: one report has many history entries; one user makes many status changes.
- Delete behavior: RESTRICT for both FKs.

### MaintenanceNotifications

- `Id` bigint, PK
- `RecipientUserId` string(450), FK → `AspNetUsers.Id`
- `ReportId` int, FK → `MaintenanceReports.Id`
- `Kind` int enum: `NewReport=0`, `StatusChanged=1`, `PublicNote=2`
- `Status` int, nullable maintenance status
- `EventId` uniqueidentifier
- `CreatedAtUtc` datetime2
- `ReadAtUtc` datetime2, nullable
- Unique: (`RecipientUserId`, `EventId`) to avoid duplicate delivery
- Index: (`RecipientUserId`, `ReadAtUtc`, `CreatedAtUtc`)
- Relationships: one user receives many notifications; one report produces many notifications.
- Delete behavior: RESTRICT for both FKs.

## Relationship summary

- `AspNetUsers` M:N `AspNetRoles` through `AspNetUserRoles`.
- `AspNetUsers` 1:N user claims, logins, tokens, OTP challenges, lost-and-found submissions, maintenance reports, maintenance notes, maintenance history changes, and maintenance notifications.
- `AspNetRoles` 1:N role claims.
- `Buildings` 1:N building codes, contents, aliases, entrances, and maintenance reports.
- `CampusNodes` 1:N campus edges as start node and 1:N campus edges as end node.
- `CampusNodes` 1:N campus entrances.
- `CampusEntrances` 1:N entrance section codes.
- `SecurityOffices` 1:N lost-and-found items; the item-side FK is optional.
- `MaintenanceReports` 1:N photos, notes, status-history entries, and notifications.

## Important delete rules

- CASCADE: user → OTP challenges; building → campus entrances; entrance → entrance sections; standard ASP.NET Identity dependent rows.
- RESTRICT: core audit and operational relations, including users/buildings referenced by reports, users/offices referenced by lost-and-found items, nodes referenced by edges/entrances, and maintenance report child records.
- Because maintenance child FKs are RESTRICT, application code explicitly deletes notifications, notes, history, and photos before deleting a report.

## ERD generation instructions

Create a crow's-foot ERD. Use `PK`, `FK`, `UQ`, and `NULL` markers on attributes. Show associative tables such as `AspNetUserRoles` and composite-key tables such as `CampusEntranceSections` explicitly. Use separate colors or subgraphs for the five domains, while keeping cross-domain foreign keys visible.
