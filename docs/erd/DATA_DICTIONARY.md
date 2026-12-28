# UniSphere ? Data dictionary

Snapshot: 2026-11-04. Source: EF Core design-time model, not a verified live database. SQL Server types, nullability, primary/foreign keys, EF delete behavior, indexes and check constraints are listed below. No application records or credential values are included.

25 mapped tables; 173 columns; 26 foreign keys. `__EFMigrationsHistory` is an EF infrastructure table outside this application model.

## dbo.AspNetRoleClaims

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `int` | NO | PK |
| `ClaimType` | `nvarchar(max)` | YES |  |
| `ClaimValue` | `nvarchar(max)` | YES |  |
| `RoleId` | `nvarchar(450)` | NO | FK |

Foreign keys:

- `(RoleId)` ? `dbo.AspNetRoles(Id)`; delete: **Cascade**.

Indexes:

- `IX_AspNetRoleClaims_RoleId`: `(RoleId)`.

## dbo.AspNetRoles

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `nvarchar(450)` | NO | PK |
| `ConcurrencyStamp` | `nvarchar(max)` | YES |  |
| `Name` | `nvarchar(256)` | YES |  |
| `NormalizedName` | `nvarchar(256)` | YES |  |

Indexes:

- `RoleNameIndex`: `(NormalizedName)` **UNIQUE**; filter: `[NormalizedName] IS NOT NULL`.

## dbo.AspNetUserClaims

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `int` | NO | PK |
| `ClaimType` | `nvarchar(max)` | YES |  |
| `ClaimValue` | `nvarchar(max)` | YES |  |
| `UserId` | `nvarchar(450)` | NO | FK |

Foreign keys:

- `(UserId)` ? `dbo.AspNetUsers(Id)`; delete: **Cascade**.

Indexes:

- `IX_AspNetUserClaims_UserId`: `(UserId)`.

## dbo.AspNetUserLogins

Primary key: `(LoginProvider, ProviderKey)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `LoginProvider` | `nvarchar(450)` | NO | PK |
| `ProviderKey` | `nvarchar(450)` | NO | PK |
| `ProviderDisplayName` | `nvarchar(max)` | YES |  |
| `UserId` | `nvarchar(450)` | NO | FK |

Foreign keys:

- `(UserId)` ? `dbo.AspNetUsers(Id)`; delete: **Cascade**.

Indexes:

- `IX_AspNetUserLogins_UserId`: `(UserId)`.

## dbo.AspNetUserRoles

Primary key: `(UserId, RoleId)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `UserId` | `nvarchar(450)` | NO | PK, FK |
| `RoleId` | `nvarchar(450)` | NO | PK, FK |

Foreign keys:

- `(RoleId)` ? `dbo.AspNetRoles(Id)`; delete: **Cascade**.
- `(UserId)` ? `dbo.AspNetUsers(Id)`; delete: **Cascade**.

Indexes:

- `IX_AspNetUserRoles_RoleId`: `(RoleId)`.

## dbo.AspNetUsers

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `nvarchar(450)` | NO | PK |
| `AccessFailedCount` | `int` | NO |  |
| `ConcurrencyStamp` | `nvarchar(max)` | YES |  |
| `Email` | `nvarchar(256)` | YES |  |
| `EmailConfirmed` | `bit` | NO |  |
| `FullName` | `nvarchar(max)` | NO |  |
| `LockoutEnabled` | `bit` | NO |  |
| `LockoutEnd` | `datetimeoffset` | YES |  |
| `NormalizedEmail` | `nvarchar(256)` | YES |  |
| `NormalizedUserName` | `nvarchar(256)` | YES |  |
| `PasswordHash` | `nvarchar(max)` | YES |  |
| `PhoneNumber` | `nvarchar(max)` | YES |  |
| `PhoneNumberConfirmed` | `bit` | NO |  |
| `SecurityStamp` | `nvarchar(max)` | YES |  |
| `StudentId` | `nvarchar(64)` | YES |  |
| `TwoFactorEnabled` | `bit` | NO |  |
| `UserName` | `nvarchar(256)` | YES |  |

Indexes:

- `EmailIndex`: `(NormalizedEmail)`.
- `UserNameIndex`: `(NormalizedUserName)` **UNIQUE**; filter: `[NormalizedUserName] IS NOT NULL`.
- `IX_AspNetUsers_StudentId`: `(StudentId)` **UNIQUE**; filter: `[StudentId] IS NOT NULL`.

## dbo.AspNetUserTokens

Primary key: `(UserId, LoginProvider, Name)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `UserId` | `nvarchar(450)` | NO | PK, FK |
| `LoginProvider` | `nvarchar(450)` | NO | PK |
| `Name` | `nvarchar(450)` | NO | PK |
| `Value` | `nvarchar(max)` | YES |  |

Foreign keys:

- `(UserId)` ? `dbo.AspNetUsers(Id)`; delete: **Cascade**.

## dbo.BuildingAliases

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `int` | NO | PK |
| `BuildingId` | `int` | NO | FK |
| `IsActive` | `bit` | NO |  |
| `Name` | `nvarchar(150)` | NO |  |
| `SeedKey` | `nvarchar(80)` | YES |  |

Foreign keys:

- `(BuildingId)` ? `dbo.Buildings(Id)`; delete: **Restrict**.

Indexes:

- `IX_BuildingAliases_BuildingId_Name`: `(BuildingId, Name)` **UNIQUE**.
- `IX_BuildingAliases_BuildingId_SeedKey`: `(BuildingId, SeedKey)` **UNIQUE**; filter: `[SeedKey] IS NOT NULL`.

## dbo.BuildingCodes

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `int` | NO | PK |
| `BuildingId` | `int` | NO | FK |
| `IsActive` | `bit` | NO |  |
| `SeedKey` | `nvarchar(80)` | YES |  |
| `Value` | `nvarchar(30)` | NO |  |

Foreign keys:

- `(BuildingId)` ? `dbo.Buildings(Id)`; delete: **Restrict**.

Indexes:

- `IX_BuildingCodes_Value`: `(Value)` **UNIQUE**.
- `IX_BuildingCodes_BuildingId_SeedKey`: `(BuildingId, SeedKey)` **UNIQUE**; filter: `[SeedKey] IS NOT NULL`.

## dbo.BuildingContents

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `int` | NO | PK |
| `BuildingId` | `int` | NO | FK |
| `IsActive` | `bit` | NO |  |
| `Name` | `nvarchar(150)` | NO |  |
| `SeedKey` | `nvarchar(80)` | YES |  |
| `Type` | `int` | NO |  |

Foreign keys:

- `(BuildingId)` ? `dbo.Buildings(Id)`; delete: **Restrict**.

Indexes:

- `IX_BuildingContents_BuildingId_Name`: `(BuildingId, Name)` **UNIQUE**.
- `IX_BuildingContents_BuildingId_SeedKey`: `(BuildingId, SeedKey)` **UNIQUE**; filter: `[SeedKey] IS NOT NULL`.

## dbo.Buildings

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `int` | NO | PK |
| `Category` | `nvarchar(40)` | NO |  |
| `Code` | `nvarchar(30)` | NO |  |
| `CreatedAt` | `datetime2` | NO |  |
| `Description` | `nvarchar(2000)` | NO |  |
| `ImagePath` | `nvarchar(500)` | YES |  |
| `IsActive` | `bit` | NO |  |
| `Latitude` | `float` | YES |  |
| `Longitude` | `float` | YES |  |
| `Name` | `nvarchar(150)` | NO |  |
| `OfficialNameConfirmed` | `bit` | NO |  |
| `ReferenceKey` | `nvarchar(60)` | YES |  |

Indexes:

- `IX_Buildings_Code`: `(Code)` **UNIQUE**.
- `IX_Buildings_ReferenceKey`: `(ReferenceKey)` **UNIQUE**; filter: `[ReferenceKey] IS NOT NULL`.

Check constraints:

- `CK_Building_Coordinates`: `([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180)`.

## dbo.CampusEdges

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `int` | NO | PK |
| `CreatedAt` | `datetime2` | NO |  |
| `DistanceMeters` | `float` | NO |  |
| `EndNodeId` | `int` | NO | FK |
| `IsActive` | `bit` | NO |  |
| `IsStairs` | `bit` | NO |  |
| `StartNodeId` | `int` | NO | FK |

Foreign keys:

- `(EndNodeId)` ? `dbo.CampusNodes(Id)`; delete: **Restrict**.
- `(StartNodeId)` ? `dbo.CampusNodes(Id)`; delete: **Restrict**.

Indexes:

- `IX_CampusEdges_EndNodeId`: `(EndNodeId)`.
- `IX_CampusEdges_StartNodeId_EndNodeId`: `(StartNodeId, EndNodeId)` **UNIQUE**.

Check constraints:

- `CK_CampusEdges_Distance`: `[DistanceMeters] > 0`.
- `CK_CampusEdges_NodeOrder`: `[StartNodeId] < [EndNodeId]`.

## dbo.CampusEntrances

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `int` | NO | PK |
| `BuildingId` | `int` | NO | FK |
| `CampusNodeId` | `int` | NO | FK |
| `IsActive` | `bit` | NO |  |
| `Name` | `nvarchar(150)` | YES |  |

Foreign keys:

- `(BuildingId)` ? `dbo.Buildings(Id)`; delete: **Cascade**.
- `(CampusNodeId)` ? `dbo.CampusNodes(Id)`; delete: **Restrict**.

Indexes:

- `IX_CampusEntrances_BuildingId`: `(BuildingId)`.
- `IX_CampusEntrances_CampusNodeId`: `(CampusNodeId)`.

## dbo.CampusEntranceSections

Primary key: `(CampusEntranceId, Code)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `CampusEntranceId` | `int` | NO | PK, FK |
| `Code` | `nvarchar(30)` | NO | PK |

Foreign keys:

- `(CampusEntranceId)` ? `dbo.CampusEntrances(Id)`; delete: **Cascade**.

## dbo.CampusNodes

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `int` | NO | PK |
| `CreatedAt` | `datetime2` | NO |  |
| `IsActive` | `bit` | NO |  |
| `Latitude` | `float` | NO |  |
| `Longitude` | `float` | NO |  |

Check constraints:

- `CK_CampusNodes_Coordinates`: `[Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180`.

## dbo.CampusSeedExclusions

Primary key: `(Key)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Key` | `nvarchar(160)` | NO | PK |

## dbo.EmailOtpChallenges

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `bigint` | NO | PK |
| `CodeHash` | `nvarchar(512)` | NO |  |
| `CreatedAtUtc` | `datetimeoffset` | NO |  |
| `DeliveryState` | `int` | NO |  |
| `ExpiresAtUtc` | `datetimeoffset` | NO |  |
| `FailedAttemptCount` | `int` | NO |  |
| `Purpose` | `int` | NO |  |
| `ResetGrantExpiresAtUtc` | `datetimeoffset` | YES |  |
| `ResetGrantHash` | `nvarchar(64)` | YES |  |
| `UsedAtUtc` | `datetimeoffset` | YES |  |
| `UserId` | `nvarchar(450)` | NO | FK |
| `Version` | `rowversion` | NO |  |

Foreign keys:

- `(UserId)` ? `dbo.AspNetUsers(Id)`; delete: **Cascade**.

Indexes:

- `IX_EmailOtpChallenges_UserId_Purpose`: `(UserId, Purpose)` **UNIQUE**.

## dbo.ImageCleanupJobs

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `bigint` | NO | PK |
| `Attempts` | `int` | NO |  |
| `DeletionClaimed` | `bit` | NO |  |
| `ImagePath` | `nvarchar(250)` | NO |  |
| `NotBeforeUtc` | `datetimeoffset` | NO |  |
| `UploadCompleted` | `bit` | NO |  |

## dbo.LostAndFoundItems

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `int` | NO | PK |
| `CardOwnerFaculty` | `nvarchar(200)` | YES |  |
| `CardOwnerMajor` | `nvarchar(200)` | YES |  |
| `CardOwnerName` | `nvarchar(200)` | YES |  |
| `CardOwnerUniversityNumber` | `nvarchar(9)` | YES |  |
| `CreatedAt` | `datetime2` | NO |  |
| `Description` | `nvarchar(2000)` | YES |  |
| `FoundLocation` | `nvarchar(200)` | NO |  |
| `ImagePath` | `nvarchar(160)` | NO |  |
| `IsUniversityCard` | `bit` | NO |  |
| `RowVersion` | `rowversion` | NO |  |
| `SecurityOfficeId` | `int` | YES | FK |
| `Status` | `int` | NO |  |
| `StudentUniversityNumber` | `nvarchar(254)` | NO |  |
| `UpdatedAt` | `datetime2` | YES |  |
| `UserId` | `nvarchar(450)` | NO | FK |

Foreign keys:

- `(SecurityOfficeId)` ? `dbo.SecurityOffices(Id)`; delete: **Restrict**.
- `(UserId)` ? `dbo.AspNetUsers(Id)`; delete: **Restrict**.

Indexes:

- `IX_LostAndFoundItems_CardOwnerUniversityNumber`: `(CardOwnerUniversityNumber)`.
- `IX_LostAndFoundItems_SecurityOfficeId`: `(SecurityOfficeId)`.
- `IX_LostAndFoundItems_StudentUniversityNumber`: `(StudentUniversityNumber)`.
- `IX_LostAndFoundItems_UserId_Status`: `(UserId, Status)`.

## dbo.MaintenanceNotifications

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `bigint` | NO | PK |
| `CreatedAtUtc` | `datetime2` | NO |  |
| `EventId` | `uniqueidentifier` | NO |  |
| `Kind` | `int` | NO |  |
| `ReadAtUtc` | `datetime2` | YES |  |
| `RecipientUserId` | `nvarchar(450)` | NO | FK |
| `ReportId` | `int` | NO | FK |
| `Status` | `int` | YES |  |

Foreign keys:

- `(RecipientUserId)` ? `dbo.AspNetUsers(Id)`; delete: **Restrict**.
- `(ReportId)` ? `dbo.MaintenanceReports(Id)`; delete: **Restrict**.

Indexes:

- `IX_MaintenanceNotifications_ReportId`: `(ReportId)`.
- `IX_MaintenanceNotifications_RecipientUserId_EventId`: `(RecipientUserId, EventId)` **UNIQUE**.
- `IX_MaintenanceNotifications_RecipientUserId_ReadAtUtc_CreatedAtUtc`: `(RecipientUserId, ReadAtUtc, CreatedAtUtc)`.

## dbo.MaintenanceReportNotes

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `int` | NO | PK |
| `AuthorUserId` | `nvarchar(450)` | NO | FK |
| `Content` | `nvarchar(2000)` | NO |  |
| `CreatedAtUtc` | `datetime2` | NO |  |
| `IsPublic` | `bit` | NO |  |
| `ReportId` | `int` | NO | FK |
| `RequestId` | `uniqueidentifier` | NO |  |

Foreign keys:

- `(AuthorUserId)` ? `dbo.AspNetUsers(Id)`; delete: **Restrict**.
- `(ReportId)` ? `dbo.MaintenanceReports(Id)`; delete: **Restrict**.

Indexes:

- `IX_MaintenanceReportNotes_AuthorUserId`: `(AuthorUserId)`.
- `IX_MaintenanceReportNotes_ReportId_AuthorUserId_RequestId`: `(ReportId, AuthorUserId, RequestId)` **UNIQUE**.

## dbo.MaintenanceReportPhotos

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `int` | NO | PK |
| `CleanupClaimed` | `bit` | NO |  |
| `CreatedAtUtc` | `datetime2` | NO |  |
| `ReportId` | `int` | YES | FK |
| `RowVersion` | `rowversion` | NO |  |
| `SizeBytes` | `bigint` | NO |  |
| `StorageKey` | `nvarchar(100)` | NO |  |
| `UploadCompleted` | `bit` | NO |  |

Foreign keys:

- `(ReportId)` ? `dbo.MaintenanceReports(Id)`; delete: **Restrict**.

Indexes:

- `IX_MaintenanceReportPhotos_StorageKey`: `(StorageKey)` **UNIQUE**.
- `IX_MaintenanceReportPhotos_ReportId_CreatedAtUtc`: `(ReportId, CreatedAtUtc)`.

## dbo.MaintenanceReports

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `int` | NO | PK |
| `BuildingId` | `int` | NO | FK |
| `Category` | `int` | NO |  |
| `CreatedAtUtc` | `datetime2` | NO |  |
| `Description` | `nvarchar(2000)` | NO |  |
| `Floor` | `nvarchar(60)` | YES |  |
| `LocationKey` | `nvarchar(250)` | YES |  |
| `LocationType` | `int` | YES |  |
| `ReporterUserId` | `nvarchar(450)` | NO | FK |
| `ResolvedAtUtc` | `datetime2` | YES |  |
| `RoomNumber` | `nvarchar(100)` | YES |  |
| `RowVersion` | `rowversion` | NO |  |
| `Section` | `nvarchar(30)` | YES |  |
| `Status` | `int` | NO |  |
| `SubmissionId` | `uniqueidentifier` | YES |  |
| `UpdatedAtUtc` | `datetime2` | YES |  |

Foreign keys:

- `(BuildingId)` ? `dbo.Buildings(Id)`; delete: **Restrict**.
- `(ReporterUserId)` ? `dbo.AspNetUsers(Id)`; delete: **Restrict**.

Indexes:

- `IX_MaintenanceReports_BuildingId`: `(BuildingId)`.
- `IX_MaintenanceReports_ReporterUserId_SubmissionId`: `(ReporterUserId, SubmissionId)` **UNIQUE**; filter: `[SubmissionId] IS NOT NULL`.
- `IX_MaintenanceReports_Category_CreatedAtUtc_Id`: `(Category, CreatedAtUtc, Id)`.
- `IX_MaintenanceReports_ReporterUserId_CreatedAtUtc_Id`: `(ReporterUserId, CreatedAtUtc, Id)`.
- `IX_MaintenanceReports_Status_CreatedAtUtc_Id`: `(Status, CreatedAtUtc, Id)`.
- `IX_MaintenanceReports_BuildingId_Category_LocationKey_Status`: `(BuildingId, Category, LocationKey, Status)`.

Check constraints:

- `CK_MaintenanceReports_Category`: `[Category] IN (1,2,3,4,5,6)`.
- `CK_MaintenanceReports_LocationType`: `[LocationType] IS NULL OR [LocationType] IN (1,2,3,4,5,6)`.
- `CK_MaintenanceReports_Resolution`: `([Status] = 2 AND [ResolvedAtUtc] IS NOT NULL) OR ([Status] <> 2 AND [ResolvedAtUtc] IS NULL)`.
- `CK_MaintenanceReports_Status`: `[Status] IN (0,1,2)`.

## dbo.MaintenanceStatusHistory

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `int` | NO | PK |
| `ChangedAtUtc` | `datetime2` | NO |  |
| `ChangedByUserId` | `nvarchar(450)` | NO | FK |
| `NewStatus` | `int` | NO |  |
| `PreviousStatus` | `int` | NO |  |
| `ReportId` | `int` | NO | FK |

Foreign keys:

- `(ChangedByUserId)` ? `dbo.AspNetUsers(Id)`; delete: **Restrict**.
- `(ReportId)` ? `dbo.MaintenanceReports(Id)`; delete: **Restrict**.

Indexes:

- `IX_MaintenanceStatusHistory_ChangedByUserId`: `(ChangedByUserId)`.
- `IX_MaintenanceStatusHistory_ReportId_ChangedAtUtc`: `(ReportId, ChangedAtUtc)`.

Check constraints:

- `CK_MaintenanceHistory_Status`: `[PreviousStatus] IN (0,1,2) AND [NewStatus] IN (0,1,2) AND [PreviousStatus] <> [NewStatus]`.

## dbo.SecurityOffices

Primary key: `(Id)`.

| Column | SQL Server type | Nullable | Key |
| --- | --- | --- | --- |
| `Id` | `int` | NO | PK |
| `Faculty` | `nvarchar(150)` | YES |  |
| `IsActive` | `bit` | NO |  |
| `Latitude` | `float` | YES |  |
| `Longitude` | `float` | YES |  |
| `Name` | `nvarchar(120)` | NO |  |
| `RoomCode` | `nvarchar(60)` | YES |  |

Indexes:

- `IX_SecurityOffices_Name`: `(Name)` **UNIQUE**.

Check constraints:

- `CK_SecurityOffices_Location`: `([Latitude] IS NULL AND [Longitude] IS NULL AND [IsActive] = 0) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180)`.

