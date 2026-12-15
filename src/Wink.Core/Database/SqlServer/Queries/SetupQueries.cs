namespace Wink.Core.Database.SqlServer.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// Schema statements for SqlServer.
    /// </summary>
    public static class SetupQueries
    {
        /// <summary>
        /// Creates the table that tracks applied migrations.
        /// </summary>
        public const string MigrationTable =
            "IF OBJECT_ID(N'dbo.schema_migrations', N'U') IS NULL CREATE TABLE dbo.schema_migrations (version INT PRIMARY KEY, description NVARCHAR(512) NOT NULL, appliedutc DATETIME2(7) NOT NULL)";

        /// <summary>
        /// Migrations in version order. Never edit a released migration: add a new one.
        /// </summary>
        /// <returns>Migrations.</returns>
        public static IReadOnlyList<SchemaMigration> Migrations()
        {
            return new List<SchemaMigration>
            {
                new SchemaMigration(1, "Initial schema", new List<string>
                {
                    "IF OBJECT_ID(N'dbo.users', N'U') IS NULL CREATE TABLE dbo.users (id NVARCHAR(64) NOT NULL PRIMARY KEY, email NVARCHAR(256) "
                    + "NOT NULL, firstname NVARCHAR(128) NULL, lastname NVARCHAR(128) NULL, passwordhash NVARCHAR(256) NULL, passwordisdefault BIT "
                    + "NOT NULL, active BIT NOT NULL, isprotected BIT NOT NULL, createdutc DATETIME2(7) NOT NULL, lastupdateutc DATETIME2(7) NOT "
                    + "NULL)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_users_email') CREATE UNIQUE INDEX uq_users_email ON dbo.users "
                    + "(email)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_users_createdutc') CREATE INDEX idx_users_createdutc ON "
                    + "dbo.users (createdutc)",
                    "IF OBJECT_ID(N'dbo.credentials', N'U') IS NULL CREATE TABLE dbo.credentials (id NVARCHAR(64) NOT NULL PRIMARY KEY, userid "
                    + "NVARCHAR(64) NOT NULL, name NVARCHAR(128) NOT NULL, accesskey NVARCHAR(128) NOT NULL, secrethash NVARCHAR(256) NULL, "
                    + "secretlastfour NVARCHAR(8) NULL, expiresutc DATETIME2(7) NULL, lastusedutc DATETIME2(7) NULL, active BIT NOT NULL, "
                    + "isprotected BIT NOT NULL, createdutc DATETIME2(7) NOT NULL, lastupdateutc DATETIME2(7) NOT NULL)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_credentials_accesskey') CREATE UNIQUE INDEX "
                    + "uq_credentials_accesskey ON dbo.credentials (accesskey)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_credentials_userid') CREATE INDEX idx_credentials_userid ON "
                    + "dbo.credentials (userid)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_credentials_createdutc') CREATE INDEX idx_credentials_createdutc "
                    + "ON dbo.credentials (createdutc)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_credentials_name') CREATE INDEX idx_credentials_name ON "
                    + "dbo.credentials (name)",
                    "IF OBJECT_ID(N'dbo.authsessions', N'U') IS NULL CREATE TABLE dbo.authsessions (id NVARCHAR(64) NOT NULL PRIMARY KEY, userid "
                    + "NVARCHAR(64) NOT NULL, credentialid NVARCHAR(64) NULL, principaltype NVARCHAR(32) NOT NULL, scheme NVARCHAR(32) NOT NULL, "
                    + "sourceip NVARCHAR(64) NULL, useragent NVARCHAR(512) NULL, expiresutc DATETIME2(7) NOT NULL, lastusedutc DATETIME2(7) NULL, "
                    + "revokedutc DATETIME2(7) NULL, revocationreason NVARCHAR(256) NULL, active BIT NOT NULL, createdutc DATETIME2(7) NOT NULL, "
                    + "lastupdateutc DATETIME2(7) NOT NULL)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_authsessions_userid') CREATE INDEX idx_authsessions_userid ON "
                    + "dbo.authsessions (userid)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_authsessions_expiresutc') CREATE INDEX "
                    + "idx_authsessions_expiresutc ON dbo.authsessions (expiresutc)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_authsessions_createdutc') CREATE INDEX "
                    + "idx_authsessions_createdutc ON dbo.authsessions (createdutc)",
                    "IF OBJECT_ID(N'dbo.auditrecords', N'U') IS NULL CREATE TABLE dbo.auditrecords (id NVARCHAR(64) NOT NULL PRIMARY KEY, "
                    + "eventtype NVARCHAR(32) NOT NULL, outcome NVARCHAR(32) NOT NULL, principaltype NVARCHAR(32) NOT NULL, principalid "
                    + "NVARCHAR(64) NULL, principalname NVARCHAR(256) NULL, resourcetype NVARCHAR(32) NOT NULL, operation NVARCHAR(32) NOT NULL, "
                    + "resourceid NVARCHAR(64) NULL, reason NVARCHAR(512) NULL, sourceip NVARCHAR(64) NULL, requestid NVARCHAR(64) NULL, method "
                    + "NVARCHAR(16) NULL, path NVARCHAR(1024) NULL, createdutc DATETIME2(7) NOT NULL, lastupdateutc DATETIME2(7) NOT NULL)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_auditrecords_createdutc') CREATE INDEX "
                    + "idx_auditrecords_createdutc ON dbo.auditrecords (createdutc)",
                    "IF OBJECT_ID(N'dbo.cameras', N'U') IS NULL CREATE TABLE dbo.cameras (id NVARCHAR(64) NOT NULL PRIMARY KEY, name "
                    + "NVARCHAR(128) NOT NULL, location NVARCHAR(128) NULL, manufacturer NVARCHAR(128) NULL, model NVARCHAR(128) NULL, "
                    + "firmwareversion NVARCHAR(128) NULL, serialnumber NVARCHAR(128) NULL, hostname NVARCHAR(256) NULL, detectedhostname "
                    + "NVARCHAR(256) NULL, onvifport INT NOT NULL, endpointid NVARCHAR(256) NULL, username NVARCHAR(128) NULL, passwordencrypted "
                    + "NVARCHAR(1024) NULL, mainstreamurl NVARCHAR(1024) NULL, substreamurl NVARCHAR(1024) NULL, recordingmode NVARCHAR(32) NOT "
                    + "NULL, audioenabled BIT NOT NULL, motionenabled BIT NOT NULL, motionsensitivity INT NOT NULL, analysisenabled BIT NOT NULL, "
                    + "status NVARCHAR(32) NOT NULL, statusmessage NVARCHAR(512) NULL, lastseenutc DATETIME2(7) NULL, isnew BIT NOT NULL, "
                    + "discoveredutc DATETIME2(7) NULL, active BIT NOT NULL, createdutc DATETIME2(7) NOT NULL, lastupdateutc DATETIME2(7) NOT NULL)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_cameras_createdutc') CREATE INDEX idx_cameras_createdutc ON "
                    + "dbo.cameras (createdutc)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_cameras_name') CREATE INDEX idx_cameras_name ON dbo.cameras "
                    + "(name)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_cameras_hostname') CREATE INDEX idx_cameras_hostname ON "
                    + "dbo.cameras (hostname)",
                    "IF OBJECT_ID(N'dbo.recordings', N'U') IS NULL CREATE TABLE dbo.recordings (id NVARCHAR(64) NOT NULL PRIMARY KEY, cameraid "
                    + "NVARCHAR(64) NOT NULL, startutc DATETIME2(7) NOT NULL, endutc DATETIME2(7) NOT NULL, durationms BIGINT NOT NULL, sizebytes "
                    + "BIGINT NOT NULL, filepath NVARCHAR(512) NULL, hasmotion BIT NOT NULL, createdutc DATETIME2(7) NOT NULL, lastupdateutc "
                    + "DATETIME2(7) NOT NULL)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_recordings_cameraid_startutc') CREATE INDEX "
                    + "idx_recordings_cameraid_startutc ON dbo.recordings (cameraid, startutc)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_recordings_startutc') CREATE INDEX idx_recordings_startutc ON "
                    + "dbo.recordings (startutc)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_recordings_createdutc') CREATE INDEX idx_recordings_createdutc "
                    + "ON dbo.recordings (createdutc)",
                    "IF OBJECT_ID(N'dbo.clips', N'U') IS NULL CREATE TABLE dbo.clips (id NVARCHAR(64) NOT NULL PRIMARY KEY, cameraid NVARCHAR(64) "
                    + "NOT NULL, cameraname NVARCHAR(128) NOT NULL, name NVARCHAR(128) NOT NULL, startutc DATETIME2(7) NOT NULL, endutc "
                    + "DATETIME2(7) NOT NULL, durationms BIGINT NOT NULL, sizebytes BIGINT NOT NULL, status NVARCHAR(32) NOT NULL, statusmessage "
                    + "NVARCHAR(512) NULL, filepath NVARCHAR(512) NULL, createdby NVARCHAR(256) NULL, createdutc DATETIME2(7) NOT NULL, "
                    + "lastupdateutc DATETIME2(7) NOT NULL)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_clips_cameraid_startutc') CREATE INDEX "
                    + "idx_clips_cameraid_startutc ON dbo.clips (cameraid, startutc)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_clips_createdutc') CREATE INDEX idx_clips_createdutc ON "
                    + "dbo.clips (createdutc)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_clips_name') CREATE INDEX idx_clips_name ON dbo.clips (name)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_clips_status') CREATE INDEX idx_clips_status ON dbo.clips "
                    + "(status)",
                    "IF OBJECT_ID(N'dbo.cameraevents', N'U') IS NULL CREATE TABLE dbo.cameraevents (id NVARCHAR(64) NOT NULL PRIMARY KEY, "
                    + "cameraid NVARCHAR(64) NOT NULL, eventtype NVARCHAR(32) NOT NULL, startutc DATETIME2(7) NOT NULL, endutc DATETIME2(7) NULL, "
                    + "score FLOAT NOT NULL, message NVARCHAR(512) NULL, snapshotpath NVARCHAR(512) NULL, summary NVARCHAR(MAX) NULL, acknowledged "
                    + "BIT NOT NULL, acknowledgedutc DATETIME2(7) NULL, acknowledgedby NVARCHAR(256) NULL, createdutc DATETIME2(7) NOT NULL, "
                    + "lastupdateutc DATETIME2(7) NOT NULL)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_cameraevents_cameraid_startutc') CREATE INDEX "
                    + "idx_cameraevents_cameraid_startutc ON dbo.cameraevents (cameraid, startutc)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_cameraevents_acknowledged') CREATE INDEX "
                    + "idx_cameraevents_acknowledged ON dbo.cameraevents (acknowledged)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_cameraevents_createdutc') CREATE INDEX "
                    + "idx_cameraevents_createdutc ON dbo.cameraevents (createdutc)",
                    "IF OBJECT_ID(N'dbo.aiconnections', N'U') IS NULL CREATE TABLE dbo.aiconnections (id NVARCHAR(64) NOT NULL PRIMARY KEY, name "
                    + "NVARCHAR(128) NOT NULL, kind NVARCHAR(32) NOT NULL, provider NVARCHAR(32) NOT NULL, model NVARCHAR(256) NULL, active BIT NOT "
                    + "NULL, fields NVARCHAR(MAX) NULL, secretsencrypted NVARCHAR(MAX) NULL, createdutc DATETIME2(7) NOT NULL, lastupdateutc "
                    + "DATETIME2(7) NOT NULL)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_aiconnections_name') CREATE INDEX idx_aiconnections_name ON "
                    + "dbo.aiconnections (name)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_aiconnections_createdutc') CREATE INDEX "
                    + "idx_aiconnections_createdutc ON dbo.aiconnections (createdutc)",
                    "IF OBJECT_ID(N'dbo.requesthistory', N'U') IS NULL CREATE TABLE dbo.requesthistory (id NVARCHAR(64) NOT NULL PRIMARY KEY, "
                    + "requestid NVARCHAR(64) NULL, principalid NVARCHAR(64) NULL, principalname NVARCHAR(256) NULL, method NVARCHAR(16) NOT NULL, "
                    + "path NVARCHAR(1024) NOT NULL, url NVARCHAR(2048) NOT NULL, statuscode INT NOT NULL, success BIT NOT NULL, durationms FLOAT "
                    + "NOT NULL, sourceip NVARCHAR(128) NULL, requestcontenttype NVARCHAR(256) NULL, responsecontenttype NVARCHAR(256) NULL, "
                    + "requestbody NVARCHAR(MAX) NULL, requestbodybytes BIGINT NOT NULL, requestbodytruncated BIT NOT NULL, responsebody "
                    + "NVARCHAR(MAX) NULL, responsebodybytes BIGINT NOT NULL, responsebodytruncated BIT NOT NULL, createdutc DATETIME2(7) NOT NULL, "
                    + "completedutc DATETIME2(7) NULL)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_requesthistory_createdutc') CREATE INDEX "
                    + "idx_requesthistory_createdutc ON dbo.requesthistory (createdutc)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_requesthistory_principalid') CREATE INDEX "
                    + "idx_requesthistory_principalid ON dbo.requesthistory (principalid)",
                    "IF OBJECT_ID(N'dbo.requesthistoryheaders', N'U') IS NULL CREATE TABLE dbo.requesthistoryheaders (entryid NVARCHAR(64) NOT "
                    + "NULL, direction NVARCHAR(16) NOT NULL, ordinal INT NOT NULL, name NVARCHAR(256) NOT NULL, value NVARCHAR(MAX) NOT NULL, "
                    + "PRIMARY KEY (entryid, direction, ordinal))"
                }),
                new SchemaMigration(2, "Public links to clips", new List<string>
                {
                    "IF COL_LENGTH(N'dbo.clips', N'sharetoken') IS NULL ALTER TABLE dbo.clips ADD sharetoken NVARCHAR(64) NULL, sharedutc DATETIME2(7) NULL",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_clips_sharetoken') CREATE UNIQUE INDEX uq_clips_sharetoken ON dbo.clips (sharetoken) "
                    + "WHERE sharetoken IS NOT NULL"
                }),
                new SchemaMigration(3, "Motion areas and keeping video without motion", new List<string>
                {
                    "IF COL_LENGTH(N'dbo.cameras', N'motionzones') IS NULL ALTER TABLE dbo.cameras ADD motionzones NVARCHAR(256) NULL, stillretentionhours INT NULL",
                    "IF COL_LENGTH(N'dbo.recordings', N'motionwatched') IS NULL ALTER TABLE dbo.recordings ADD motionwatched BIT NOT NULL CONSTRAINT df_recordings_motionwatched DEFAULT 0"
                }),
                new SchemaMigration(4, "Alerts to phones, ntfy, and webhooks", new List<string>
                {
                    "IF OBJECT_ID(N'dbo.notificationdevices', N'U') IS NULL CREATE TABLE dbo.notificationdevices (id NVARCHAR(64) NOT NULL PRIMARY "
                    + "KEY, userid NVARCHAR(64) NOT NULL, name NVARCHAR(128) NOT NULL, platform NVARCHAR(32) NOT NULL, pushtokenencrypted "
                    + "NVARCHAR(MAX) NULL, pushtokenhash NVARCHAR(64) NOT NULL, tokenlastfour NVARCHAR(8) NULL, appversion NVARCHAR(64) NULL, locale "
                    + "NVARCHAR(35) NULL, allcameras BIT NOT NULL, motionalerts BIT NOT NULL, offlinealerts BIT NOT NULL, quietstartminute INT NULL, "
                    + "quietendminute INT NULL, pauseduntilutc DATETIME2(7) NULL, relaydeviceid NVARCHAR(64) NULL, lastdeliveredutc DATETIME2(7) "
                    + "NULL, lastfailureutc DATETIME2(7) NULL, lastfailure NVARCHAR(512) NULL, lastfailurereason NVARCHAR(32) NULL, active BIT NOT NULL, inactivereason NVARCHAR(32) NULL,"
                    + " createdutc DATETIME2(7) NOT NULL, lastupdateutc DATETIME2(7) NOT NULL)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'uq_notificationdevices_pushtokenhash') CREATE UNIQUE INDEX "
                    + "uq_notificationdevices_pushtokenhash ON dbo.notificationdevices (pushtokenhash)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_notificationdevices_userid') CREATE INDEX "
                    + "idx_notificationdevices_userid ON dbo.notificationdevices (userid)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_notificationdevices_name') CREATE INDEX "
                    + "idx_notificationdevices_name ON dbo.notificationdevices (name)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_notificationdevices_createdutc') CREATE INDEX "
                    + "idx_notificationdevices_createdutc ON dbo.notificationdevices (createdutc)",
                    "IF OBJECT_ID(N'dbo.notificationdevicecameras', N'U') IS NULL CREATE TABLE dbo.notificationdevicecameras (deviceid NVARCHAR(64)"
                    + " NOT NULL, cameraid NVARCHAR(64) NOT NULL, PRIMARY KEY (deviceid, cameraid))",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_notificationdevicecameras_cameraid') CREATE INDEX "
                    + "idx_notificationdevicecameras_cameraid ON dbo.notificationdevicecameras (cameraid)",
                    "IF OBJECT_ID(N'dbo.notificationchannels', N'U') IS NULL CREATE TABLE dbo.notificationchannels (id NVARCHAR(64) NOT NULL "
                    + "PRIMARY KEY, name NVARCHAR(128) NOT NULL, type NVARCHAR(32) NOT NULL, url NVARCHAR(2048) NOT NULL, topic NVARCHAR(64) NULL, "
                    + "secretencrypted NVARCHAR(MAX) NULL, secretlastfour NVARCHAR(8) NULL, allcameras BIT NOT NULL, motionalerts BIT NOT NULL, "
                    + "offlinealerts BIT NOT NULL, attachsnapshot BIT NOT NULL, lastdeliveredutc DATETIME2(7) NULL, lastfailureutc DATETIME2(7) NULL,"
                    + " lastfailure NVARCHAR(512) NULL, lastfailurereason NVARCHAR(32) NULL, active BIT NOT NULL, createdutc DATETIME2(7) NOT NULL, lastupdateutc DATETIME2(7) NOT NULL)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_notificationchannels_name') CREATE INDEX "
                    + "idx_notificationchannels_name ON dbo.notificationchannels (name)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_notificationchannels_createdutc') CREATE INDEX "
                    + "idx_notificationchannels_createdutc ON dbo.notificationchannels (createdutc)",
                    "IF OBJECT_ID(N'dbo.notificationchannelcameras', N'U') IS NULL CREATE TABLE dbo.notificationchannelcameras (channelid "
                    + "NVARCHAR(64) NOT NULL, cameraid NVARCHAR(64) NOT NULL, PRIMARY KEY (channelid, cameraid))",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_notificationchannelcameras_cameraid') CREATE INDEX "
                    + "idx_notificationchannelcameras_cameraid ON dbo.notificationchannelcameras (cameraid)",
                    "IF OBJECT_ID(N'dbo.notificationdeliveries', N'U') IS NULL CREATE TABLE dbo.notificationdeliveries (id NVARCHAR(64) NOT NULL "
                    + "PRIMARY KEY, eventid NVARCHAR(64) NULL, cameraid NVARCHAR(64) NULL, eventtype NVARCHAR(32) NOT NULL, targettype NVARCHAR(32) "
                    + "NOT NULL, targetid NVARCHAR(64) NOT NULL, sender NVARCHAR(32) NOT NULL, outcome NVARCHAR(32) NOT NULL, statuscode INT NULL, "
                    + "error NVARCHAR(512) NULL, reason NVARCHAR(32) NULL, reasonuntilutc DATETIME2(7) NULL, attempts INT NOT NULL, durationms BIGINT NOT NULL, createdutc DATETIME2(7) NOT NULL, lastupdateutc "
                    + "DATETIME2(7) NOT NULL)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_notificationdeliveries_createdutc') CREATE INDEX "
                    + "idx_notificationdeliveries_createdutc ON dbo.notificationdeliveries (createdutc)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_notificationdeliveries_eventid') CREATE INDEX "
                    + "idx_notificationdeliveries_eventid ON dbo.notificationdeliveries (eventid)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_notificationdeliveries_cameraid') CREATE INDEX "
                    + "idx_notificationdeliveries_cameraid ON dbo.notificationdeliveries (cameraid)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'idx_notificationdeliveries_targetid') CREATE INDEX "
                    + "idx_notificationdeliveries_targetid ON dbo.notificationdeliveries (targetid)"
                })
            };
        }
    }
}
