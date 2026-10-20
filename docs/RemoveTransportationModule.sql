BEGIN TRANSACTION;
GO

DROP TABLE [RouteStations];
GO

DROP TABLE [Trips];
GO

DROP TABLE [Stations];
GO

DROP TABLE [BusRoutes];
GO

DROP TABLE [Buses];
GO

DROP TABLE [DriverProfiles];
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261020041050_RemoveTransportationModule', N'8.0.20');
GO

COMMIT;
GO

