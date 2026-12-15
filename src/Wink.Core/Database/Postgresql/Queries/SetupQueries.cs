namespace Wink.Core.Database.Postgresql.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// Schema statements for Postgresql.
    /// </summary>
    public static class SetupQueries
    {
        /// <summary>
        /// Creates the table that tracks applied migrations.
        /// </summary>
        public const string MigrationTable =
            "CREATE TABLE IF NOT EXISTS schema_migrations (version INTEGER PRIMARY KEY, description TEXT NOT NULL, appliedutc TIMESTAMPTZ NOT NULL)";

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
                    "CREATE TABLE IF NOT EXISTS users (id VARCHAR(64) NOT NULL PRIMARY KEY, email VARCHAR(256) NOT NULL, firstname VARCHAR(128) "
                    + "NULL, lastname VARCHAR(128) NULL, passwordhash VARCHAR(256) NULL, passwordisdefault BOOLEAN NOT NULL, active BOOLEAN NOT "
                    + "NULL, isprotected BOOLEAN NOT NULL, createdutc TIMESTAMPTZ NOT NULL, lastupdateutc TIMESTAMPTZ NOT NULL)",
                    "CREATE UNIQUE INDEX IF NOT EXISTS uq_users_email ON users (email)",
                    "CREATE INDEX IF NOT EXISTS idx_users_createdutc ON users (createdutc)",
                    "CREATE TABLE IF NOT EXISTS credentials (id VARCHAR(64) NOT NULL PRIMARY KEY, userid VARCHAR(64) NOT NULL, name VARCHAR(128) "
                    + "NOT NULL, accesskey VARCHAR(128) NOT NULL, secrethash VARCHAR(256) NULL, secretlastfour VARCHAR(8) NULL, expiresutc "
                    + "TIMESTAMPTZ NULL, lastusedutc TIMESTAMPTZ NULL, active BOOLEAN NOT NULL, isprotected BOOLEAN NOT NULL, createdutc "
                    + "TIMESTAMPTZ NOT NULL, lastupdateutc TIMESTAMPTZ NOT NULL)",
                    "CREATE UNIQUE INDEX IF NOT EXISTS uq_credentials_accesskey ON credentials (accesskey)",
                    "CREATE INDEX IF NOT EXISTS idx_credentials_userid ON credentials (userid)",
                    "CREATE INDEX IF NOT EXISTS idx_credentials_createdutc ON credentials (createdutc)",
                    "CREATE INDEX IF NOT EXISTS idx_credentials_name ON credentials (name)",
                    "CREATE TABLE IF NOT EXISTS authsessions (id VARCHAR(64) NOT NULL PRIMARY KEY, userid VARCHAR(64) NOT NULL, credentialid "
                    + "VARCHAR(64) NULL, principaltype VARCHAR(32) NOT NULL, scheme VARCHAR(32) NOT NULL, sourceip VARCHAR(64) NULL, useragent "
                    + "VARCHAR(512) NULL, expiresutc TIMESTAMPTZ NOT NULL, lastusedutc TIMESTAMPTZ NULL, revokedutc TIMESTAMPTZ NULL, "
                    + "revocationreason VARCHAR(256) NULL, active BOOLEAN NOT NULL, createdutc TIMESTAMPTZ NOT NULL, lastupdateutc TIMESTAMPTZ NOT "
                    + "NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_authsessions_userid ON authsessions (userid)",
                    "CREATE INDEX IF NOT EXISTS idx_authsessions_expiresutc ON authsessions (expiresutc)",
                    "CREATE INDEX IF NOT EXISTS idx_authsessions_createdutc ON authsessions (createdutc)",
                    "CREATE TABLE IF NOT EXISTS auditrecords (id VARCHAR(64) NOT NULL PRIMARY KEY, eventtype VARCHAR(32) NOT NULL, outcome "
                    + "VARCHAR(32) NOT NULL, principaltype VARCHAR(32) NOT NULL, principalid VARCHAR(64) NULL, principalname VARCHAR(256) NULL, "
                    + "resourcetype VARCHAR(32) NOT NULL, operation VARCHAR(32) NOT NULL, resourceid VARCHAR(64) NULL, reason VARCHAR(512) NULL, "
                    + "sourceip VARCHAR(64) NULL, requestid VARCHAR(64) NULL, method VARCHAR(16) NULL, path VARCHAR(1024) NULL, createdutc "
                    + "TIMESTAMPTZ NOT NULL, lastupdateutc TIMESTAMPTZ NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_auditrecords_createdutc ON auditrecords (createdutc)",
                    "CREATE TABLE IF NOT EXISTS cameras (id VARCHAR(64) NOT NULL PRIMARY KEY, name VARCHAR(128) NOT NULL, location VARCHAR(128) "
                    + "NULL, manufacturer VARCHAR(128) NULL, model VARCHAR(128) NULL, firmwareversion VARCHAR(128) NULL, serialnumber VARCHAR(128) "
                    + "NULL, hostname VARCHAR(256) NULL, detectedhostname VARCHAR(256) NULL, onvifport INTEGER NOT NULL, endpointid VARCHAR(256) "
                    + "NULL, username VARCHAR(128) NULL, passwordencrypted VARCHAR(1024) NULL, mainstreamurl VARCHAR(1024) NULL, substreamurl "
                    + "VARCHAR(1024) NULL, recordingmode VARCHAR(32) NOT NULL, audioenabled BOOLEAN NOT NULL, motionenabled BOOLEAN NOT NULL, "
                    + "motionsensitivity INTEGER NOT NULL, analysisenabled BOOLEAN NOT NULL, status VARCHAR(32) NOT NULL, statusmessage "
                    + "VARCHAR(512) NULL, lastseenutc TIMESTAMPTZ NULL, isnew BOOLEAN NOT NULL, discoveredutc TIMESTAMPTZ NULL, active BOOLEAN NOT "
                    + "NULL, createdutc TIMESTAMPTZ NOT NULL, lastupdateutc TIMESTAMPTZ NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_cameras_createdutc ON cameras (createdutc)",
                    "CREATE INDEX IF NOT EXISTS idx_cameras_name ON cameras (name)",
                    "CREATE INDEX IF NOT EXISTS idx_cameras_hostname ON cameras (hostname)",
                    "CREATE TABLE IF NOT EXISTS recordings (id VARCHAR(64) NOT NULL PRIMARY KEY, cameraid VARCHAR(64) NOT NULL, startutc "
                    + "TIMESTAMPTZ NOT NULL, endutc TIMESTAMPTZ NOT NULL, durationms BIGINT NOT NULL, sizebytes BIGINT NOT NULL, filepath "
                    + "VARCHAR(512) NULL, hasmotion BOOLEAN NOT NULL, createdutc TIMESTAMPTZ NOT NULL, lastupdateutc TIMESTAMPTZ NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_recordings_cameraid_startutc ON recordings (cameraid, startutc)",
                    "CREATE INDEX IF NOT EXISTS idx_recordings_startutc ON recordings (startutc)",
                    "CREATE INDEX IF NOT EXISTS idx_recordings_createdutc ON recordings (createdutc)",
                    "CREATE TABLE IF NOT EXISTS clips (id VARCHAR(64) NOT NULL PRIMARY KEY, cameraid VARCHAR(64) NOT NULL, cameraname "
                    + "VARCHAR(128) NOT NULL, name VARCHAR(128) NOT NULL, startutc TIMESTAMPTZ NOT NULL, endutc TIMESTAMPTZ NOT NULL, durationms "
                    + "BIGINT NOT NULL, sizebytes BIGINT NOT NULL, status VARCHAR(32) NOT NULL, statusmessage VARCHAR(512) NULL, filepath "
                    + "VARCHAR(512) NULL, createdby VARCHAR(256) NULL, createdutc TIMESTAMPTZ NOT NULL, lastupdateutc TIMESTAMPTZ NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_clips_cameraid_startutc ON clips (cameraid, startutc)",
                    "CREATE INDEX IF NOT EXISTS idx_clips_createdutc ON clips (createdutc)",
                    "CREATE INDEX IF NOT EXISTS idx_clips_name ON clips (name)",
                    "CREATE INDEX IF NOT EXISTS idx_clips_status ON clips (status)",
                    "CREATE TABLE IF NOT EXISTS cameraevents (id VARCHAR(64) NOT NULL PRIMARY KEY, cameraid VARCHAR(64) NOT NULL, eventtype "
                    + "VARCHAR(32) NOT NULL, startutc TIMESTAMPTZ NOT NULL, endutc TIMESTAMPTZ NULL, score DOUBLE PRECISION NOT NULL, message "
                    + "VARCHAR(512) NULL, snapshotpath VARCHAR(512) NULL, summary TEXT NULL, acknowledged BOOLEAN NOT NULL, acknowledgedutc "
                    + "TIMESTAMPTZ NULL, acknowledgedby VARCHAR(256) NULL, createdutc TIMESTAMPTZ NOT NULL, lastupdateutc TIMESTAMPTZ NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_cameraevents_cameraid_startutc ON cameraevents (cameraid, startutc)",
                    "CREATE INDEX IF NOT EXISTS idx_cameraevents_acknowledged ON cameraevents (acknowledged)",
                    "CREATE INDEX IF NOT EXISTS idx_cameraevents_createdutc ON cameraevents (createdutc)",
                    "CREATE TABLE IF NOT EXISTS aiconnections (id VARCHAR(64) NOT NULL PRIMARY KEY, name VARCHAR(128) NOT NULL, kind VARCHAR(32) "
                    + "NOT NULL, provider VARCHAR(32) NOT NULL, model VARCHAR(256) NULL, active BOOLEAN NOT NULL, fields TEXT NULL, "
                    + "secretsencrypted TEXT NULL, createdutc TIMESTAMPTZ NOT NULL, lastupdateutc TIMESTAMPTZ NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_aiconnections_name ON aiconnections (name)",
                    "CREATE INDEX IF NOT EXISTS idx_aiconnections_createdutc ON aiconnections (createdutc)",
                    "CREATE TABLE IF NOT EXISTS requesthistory (id VARCHAR(64) NOT NULL PRIMARY KEY, requestid VARCHAR(64) NULL, principalid "
                    + "VARCHAR(64) NULL, principalname VARCHAR(256) NULL, method VARCHAR(16) NOT NULL, path VARCHAR(1024) NOT NULL, url "
                    + "VARCHAR(2048) NOT NULL, statuscode INTEGER NOT NULL, success BOOLEAN NOT NULL, durationms DOUBLE PRECISION NOT NULL, "
                    + "sourceip VARCHAR(128) NULL, requestcontenttype VARCHAR(256) NULL, responsecontenttype VARCHAR(256) NULL, requestbody TEXT "
                    + "NULL, requestbodybytes BIGINT NOT NULL, requestbodytruncated BOOLEAN NOT NULL, responsebody TEXT NULL, responsebodybytes "
                    + "BIGINT NOT NULL, responsebodytruncated BOOLEAN NOT NULL, createdutc TIMESTAMPTZ NOT NULL, completedutc TIMESTAMPTZ NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_requesthistory_createdutc ON requesthistory (createdutc)",
                    "CREATE INDEX IF NOT EXISTS idx_requesthistory_principalid ON requesthistory (principalid)",
                    "CREATE TABLE IF NOT EXISTS requesthistoryheaders (entryid VARCHAR(64) NOT NULL, direction VARCHAR(16) NOT NULL, ordinal "
                    + "INTEGER NOT NULL, name VARCHAR(256) NOT NULL, value TEXT NOT NULL, PRIMARY KEY (entryid, direction, ordinal))"
                }),
                new SchemaMigration(2, "Public links to clips", new List<string>
                {
                    "ALTER TABLE clips ADD COLUMN IF NOT EXISTS sharetoken VARCHAR(64) NULL",
                    "ALTER TABLE clips ADD COLUMN IF NOT EXISTS sharedutc TIMESTAMPTZ NULL",
                    "CREATE UNIQUE INDEX IF NOT EXISTS uq_clips_sharetoken ON clips (sharetoken)"
                }),
                new SchemaMigration(3, "Motion areas and keeping video without motion", new List<string>
                {
                    "ALTER TABLE cameras ADD COLUMN IF NOT EXISTS motionzones VARCHAR(256) NULL",
                    "ALTER TABLE cameras ADD COLUMN IF NOT EXISTS stillretentionhours INTEGER NULL",
                    "ALTER TABLE recordings ADD COLUMN IF NOT EXISTS motionwatched BOOLEAN NOT NULL DEFAULT FALSE"
                }),
                new SchemaMigration(4, "Alerts to phones, ntfy, and webhooks", new List<string>
                {
                    "CREATE TABLE IF NOT EXISTS notificationdevices (id VARCHAR(64) NOT NULL PRIMARY KEY, userid VARCHAR(64) NOT NULL, name "
                    + "VARCHAR(128) NOT NULL, platform VARCHAR(32) NOT NULL, pushtokenencrypted TEXT NULL, pushtokenhash VARCHAR(64) NOT NULL, "
                    + "tokenlastfour VARCHAR(8) NULL, appversion VARCHAR(64) NULL, locale VARCHAR(35) NULL, allcameras BOOLEAN NOT NULL, motionalerts"
                    + " BOOLEAN NOT NULL, offlinealerts BOOLEAN NOT NULL, quietstartminute INTEGER NULL, quietendminute INTEGER NULL, pauseduntilutc "
                    + "TIMESTAMPTZ NULL, relaydeviceid VARCHAR(64) NULL, lastdeliveredutc TIMESTAMPTZ NULL, lastfailureutc TIMESTAMPTZ NULL, "
                    + "lastfailure VARCHAR(512) NULL, lastfailurereason VARCHAR(32) NULL, active BOOLEAN NOT NULL, inactivereason VARCHAR(32) NULL, createdutc TIMESTAMPTZ NOT NULL, "
                    + "lastupdateutc TIMESTAMPTZ NOT NULL)",
                    "CREATE UNIQUE INDEX IF NOT EXISTS uq_notificationdevices_pushtokenhash ON notificationdevices (pushtokenhash)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdevices_userid ON notificationdevices (userid)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdevices_name ON notificationdevices (name)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdevices_createdutc ON notificationdevices (createdutc)",
                    "CREATE TABLE IF NOT EXISTS notificationdevicecameras (deviceid VARCHAR(64) NOT NULL, cameraid VARCHAR(64) NOT NULL, PRIMARY "
                    + "KEY (deviceid, cameraid))",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdevicecameras_cameraid ON notificationdevicecameras (cameraid)",
                    "CREATE TABLE IF NOT EXISTS notificationchannels (id VARCHAR(64) NOT NULL PRIMARY KEY, name VARCHAR(128) NOT NULL, type "
                    + "VARCHAR(32) NOT NULL, url VARCHAR(2048) NOT NULL, topic VARCHAR(64) NULL, secretencrypted TEXT NULL, secretlastfour VARCHAR(8)"
                    + " NULL, allcameras BOOLEAN NOT NULL, motionalerts BOOLEAN NOT NULL, offlinealerts BOOLEAN NOT NULL, attachsnapshot BOOLEAN NOT "
                    + "NULL, lastdeliveredutc TIMESTAMPTZ NULL, lastfailureutc TIMESTAMPTZ NULL, lastfailure VARCHAR(512) NULL, lastfailurereason VARCHAR(32) NULL, active BOOLEAN NOT "
                    + "NULL, createdutc TIMESTAMPTZ NOT NULL, lastupdateutc TIMESTAMPTZ NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationchannels_name ON notificationchannels (name)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationchannels_createdutc ON notificationchannels (createdutc)",
                    "CREATE TABLE IF NOT EXISTS notificationchannelcameras (channelid VARCHAR(64) NOT NULL, cameraid VARCHAR(64) NOT NULL, PRIMARY "
                    + "KEY (channelid, cameraid))",
                    "CREATE INDEX IF NOT EXISTS idx_notificationchannelcameras_cameraid ON notificationchannelcameras (cameraid)",
                    "CREATE TABLE IF NOT EXISTS notificationdeliveries (id VARCHAR(64) NOT NULL PRIMARY KEY, eventid VARCHAR(64) NULL, cameraid "
                    + "VARCHAR(64) NULL, eventtype VARCHAR(32) NOT NULL, targettype VARCHAR(32) NOT NULL, targetid VARCHAR(64) NOT NULL, sender "
                    + "VARCHAR(32) NOT NULL, outcome VARCHAR(32) NOT NULL, statuscode INTEGER NULL, error VARCHAR(512) NULL, reason VARCHAR(32) NULL, reasonuntilutc TIMESTAMPTZ NULL, attempts INTEGER NOT "
                    + "NULL, durationms BIGINT NOT NULL, createdutc TIMESTAMPTZ NOT NULL, lastupdateutc TIMESTAMPTZ NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdeliveries_createdutc ON notificationdeliveries (createdutc)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdeliveries_eventid ON notificationdeliveries (eventid)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdeliveries_cameraid ON notificationdeliveries (cameraid)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdeliveries_targetid ON notificationdeliveries (targetid)"
                })
            };
        }
    }
}
