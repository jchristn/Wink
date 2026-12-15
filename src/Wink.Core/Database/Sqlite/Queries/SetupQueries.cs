namespace Wink.Core.Database.Sqlite.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// Schema statements for SQLite.
    /// </summary>
    public static class SetupQueries
    {
        /// <summary>
        /// Creates the table that tracks applied migrations.
        /// </summary>
        public const string MigrationTable =
            "CREATE TABLE IF NOT EXISTS schema_migrations (version INTEGER PRIMARY KEY, description TEXT NOT NULL, appliedutc TEXT NOT NULL)";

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
                    "CREATE TABLE IF NOT EXISTS users (id TEXT NOT NULL PRIMARY KEY, email TEXT NOT NULL, firstname TEXT NULL, lastname TEXT "
                    + "NULL, passwordhash TEXT NULL, passwordisdefault INTEGER NOT NULL, active INTEGER NOT NULL, isprotected INTEGER NOT NULL, "
                    + "createdutc TEXT NOT NULL, lastupdateutc TEXT NOT NULL)",
                    "CREATE UNIQUE INDEX IF NOT EXISTS uq_users_email ON users (email)",
                    "CREATE INDEX IF NOT EXISTS idx_users_createdutc ON users (createdutc)",
                    "CREATE TABLE IF NOT EXISTS credentials (id TEXT NOT NULL PRIMARY KEY, userid TEXT NOT NULL, name TEXT NOT NULL, accesskey "
                    + "TEXT NOT NULL, secrethash TEXT NULL, secretlastfour TEXT NULL, expiresutc TEXT NULL, lastusedutc TEXT NULL, active INTEGER "
                    + "NOT NULL, isprotected INTEGER NOT NULL, createdutc TEXT NOT NULL, lastupdateutc TEXT NOT NULL)",
                    "CREATE UNIQUE INDEX IF NOT EXISTS uq_credentials_accesskey ON credentials (accesskey)",
                    "CREATE INDEX IF NOT EXISTS idx_credentials_userid ON credentials (userid)",
                    "CREATE INDEX IF NOT EXISTS idx_credentials_createdutc ON credentials (createdutc)",
                    "CREATE INDEX IF NOT EXISTS idx_credentials_name ON credentials (name)",
                    "CREATE TABLE IF NOT EXISTS authsessions (id TEXT NOT NULL PRIMARY KEY, userid TEXT NOT NULL, credentialid TEXT NULL, "
                    + "principaltype TEXT NOT NULL, scheme TEXT NOT NULL, sourceip TEXT NULL, useragent TEXT NULL, expiresutc TEXT NOT NULL, "
                    + "lastusedutc TEXT NULL, revokedutc TEXT NULL, revocationreason TEXT NULL, active INTEGER NOT NULL, createdutc TEXT NOT NULL, "
                    + "lastupdateutc TEXT NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_authsessions_userid ON authsessions (userid)",
                    "CREATE INDEX IF NOT EXISTS idx_authsessions_expiresutc ON authsessions (expiresutc)",
                    "CREATE INDEX IF NOT EXISTS idx_authsessions_createdutc ON authsessions (createdutc)",
                    "CREATE TABLE IF NOT EXISTS auditrecords (id TEXT NOT NULL PRIMARY KEY, eventtype TEXT NOT NULL, outcome TEXT NOT NULL, "
                    + "principaltype TEXT NOT NULL, principalid TEXT NULL, principalname TEXT NULL, resourcetype TEXT NOT NULL, operation TEXT NOT "
                    + "NULL, resourceid TEXT NULL, reason TEXT NULL, sourceip TEXT NULL, requestid TEXT NULL, method TEXT NULL, path TEXT NULL, "
                    + "createdutc TEXT NOT NULL, lastupdateutc TEXT NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_auditrecords_createdutc ON auditrecords (createdutc)",
                    "CREATE TABLE IF NOT EXISTS cameras (id TEXT NOT NULL PRIMARY KEY, name TEXT NOT NULL, location TEXT NULL, manufacturer TEXT "
                    + "NULL, model TEXT NULL, firmwareversion TEXT NULL, serialnumber TEXT NULL, hostname TEXT NULL, detectedhostname TEXT NULL, "
                    + "onvifport INTEGER NOT NULL, endpointid TEXT NULL, username TEXT NULL, passwordencrypted TEXT NULL, mainstreamurl TEXT NULL, "
                    + "substreamurl TEXT NULL, recordingmode TEXT NOT NULL, audioenabled INTEGER NOT NULL, motionenabled INTEGER NOT NULL, "
                    + "motionsensitivity INTEGER NOT NULL, analysisenabled INTEGER NOT NULL, status TEXT NOT NULL, statusmessage TEXT NULL, "
                    + "lastseenutc TEXT NULL, isnew INTEGER NOT NULL, discoveredutc TEXT NULL, active INTEGER NOT NULL, createdutc TEXT NOT NULL, "
                    + "lastupdateutc TEXT NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_cameras_createdutc ON cameras (createdutc)",
                    "CREATE INDEX IF NOT EXISTS idx_cameras_name ON cameras (name)",
                    "CREATE INDEX IF NOT EXISTS idx_cameras_hostname ON cameras (hostname)",
                    "CREATE TABLE IF NOT EXISTS recordings (id TEXT NOT NULL PRIMARY KEY, cameraid TEXT NOT NULL, startutc TEXT NOT NULL, endutc "
                    + "TEXT NOT NULL, durationms INTEGER NOT NULL, sizebytes INTEGER NOT NULL, filepath TEXT NULL, hasmotion INTEGER NOT NULL, "
                    + "createdutc TEXT NOT NULL, lastupdateutc TEXT NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_recordings_cameraid_startutc ON recordings (cameraid, startutc)",
                    "CREATE INDEX IF NOT EXISTS idx_recordings_startutc ON recordings (startutc)",
                    "CREATE INDEX IF NOT EXISTS idx_recordings_createdutc ON recordings (createdutc)",
                    "CREATE TABLE IF NOT EXISTS clips (id TEXT NOT NULL PRIMARY KEY, cameraid TEXT NOT NULL, cameraname TEXT NOT NULL, name TEXT "
                    + "NOT NULL, startutc TEXT NOT NULL, endutc TEXT NOT NULL, durationms INTEGER NOT NULL, sizebytes INTEGER NOT NULL, status TEXT "
                    + "NOT NULL, statusmessage TEXT NULL, filepath TEXT NULL, createdby TEXT NULL, createdutc TEXT NOT NULL, lastupdateutc TEXT NOT "
                    + "NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_clips_cameraid_startutc ON clips (cameraid, startutc)",
                    "CREATE INDEX IF NOT EXISTS idx_clips_createdutc ON clips (createdutc)",
                    "CREATE INDEX IF NOT EXISTS idx_clips_name ON clips (name)",
                    "CREATE INDEX IF NOT EXISTS idx_clips_status ON clips (status)",
                    "CREATE TABLE IF NOT EXISTS cameraevents (id TEXT NOT NULL PRIMARY KEY, cameraid TEXT NOT NULL, eventtype TEXT NOT NULL, "
                    + "startutc TEXT NOT NULL, endutc TEXT NULL, score REAL NOT NULL, message TEXT NULL, snapshotpath TEXT NULL, summary TEXT NULL, "
                    + "acknowledged INTEGER NOT NULL, acknowledgedutc TEXT NULL, acknowledgedby TEXT NULL, createdutc TEXT NOT NULL, lastupdateutc "
                    + "TEXT NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_cameraevents_cameraid_startutc ON cameraevents (cameraid, startutc)",
                    "CREATE INDEX IF NOT EXISTS idx_cameraevents_acknowledged ON cameraevents (acknowledged)",
                    "CREATE INDEX IF NOT EXISTS idx_cameraevents_createdutc ON cameraevents (createdutc)",
                    "CREATE TABLE IF NOT EXISTS aiconnections (id TEXT NOT NULL PRIMARY KEY, name TEXT NOT NULL, kind TEXT NOT NULL, provider "
                    + "TEXT NOT NULL, model TEXT NULL, active INTEGER NOT NULL, fields TEXT NULL, secretsencrypted TEXT NULL, createdutc TEXT NOT "
                    + "NULL, lastupdateutc TEXT NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_aiconnections_name ON aiconnections (name)",
                    "CREATE INDEX IF NOT EXISTS idx_aiconnections_createdutc ON aiconnections (createdutc)",
                    "CREATE TABLE IF NOT EXISTS requesthistory (id TEXT NOT NULL PRIMARY KEY, requestid TEXT NULL, principalid TEXT NULL, "
                    + "principalname TEXT NULL, method TEXT NOT NULL, path TEXT NOT NULL, url TEXT NOT NULL, statuscode INTEGER NOT NULL, success "
                    + "INTEGER NOT NULL, durationms REAL NOT NULL, sourceip TEXT NULL, requestcontenttype TEXT NULL, responsecontenttype TEXT NULL, "
                    + "requestbody TEXT NULL, requestbodybytes INTEGER NOT NULL, requestbodytruncated INTEGER NOT NULL, responsebody TEXT NULL, "
                    + "responsebodybytes INTEGER NOT NULL, responsebodytruncated INTEGER NOT NULL, createdutc TEXT NOT NULL, completedutc TEXT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_requesthistory_createdutc ON requesthistory (createdutc)",
                    "CREATE INDEX IF NOT EXISTS idx_requesthistory_principalid ON requesthistory (principalid)",
                    "CREATE TABLE IF NOT EXISTS requesthistoryheaders (entryid TEXT NOT NULL, direction TEXT NOT NULL, ordinal INTEGER NOT NULL, "
                    + "name TEXT NOT NULL, value TEXT NOT NULL, PRIMARY KEY (entryid, direction, ordinal))"
                }),
                new SchemaMigration(2, "Public links to clips", new List<string>
                {
                    "ALTER TABLE clips ADD COLUMN sharetoken TEXT NULL",
                    "ALTER TABLE clips ADD COLUMN sharedutc TEXT NULL",
                    "CREATE UNIQUE INDEX IF NOT EXISTS uq_clips_sharetoken ON clips (sharetoken)"
                }),
                new SchemaMigration(3, "Motion areas and keeping video without motion", new List<string>
                {
                    "ALTER TABLE cameras ADD COLUMN motionzones TEXT NULL",
                    "ALTER TABLE cameras ADD COLUMN stillretentionhours INTEGER NULL",
                    "ALTER TABLE recordings ADD COLUMN motionwatched INTEGER NOT NULL DEFAULT 0"
                }),
                new SchemaMigration(4, "Alerts to phones, ntfy, and webhooks", new List<string>
                {
                    "CREATE TABLE IF NOT EXISTS notificationdevices (id TEXT NOT NULL PRIMARY KEY, userid TEXT NOT NULL, name TEXT NOT NULL, "
                    + "platform TEXT NOT NULL, pushtokenencrypted TEXT NULL, pushtokenhash TEXT NOT NULL, tokenlastfour TEXT NULL, appversion TEXT "
                    + "NULL, locale TEXT NULL, allcameras INTEGER NOT NULL, motionalerts INTEGER NOT NULL, offlinealerts INTEGER NOT NULL, "
                    + "quietstartminute INTEGER NULL, quietendminute INTEGER NULL, pauseduntilutc TEXT NULL, relaydeviceid TEXT NULL, "
                    + "lastdeliveredutc TEXT NULL, lastfailureutc TEXT NULL, lastfailure TEXT NULL, lastfailurereason TEXT NULL, active INTEGER NOT NULL, inactivereason TEXT "
                    + "NULL, createdutc TEXT NOT NULL, lastupdateutc TEXT NOT NULL)",
                    "CREATE UNIQUE INDEX IF NOT EXISTS uq_notificationdevices_pushtokenhash ON notificationdevices (pushtokenhash)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdevices_userid ON notificationdevices (userid)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdevices_name ON notificationdevices (name)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdevices_createdutc ON notificationdevices (createdutc)",
                    "CREATE TABLE IF NOT EXISTS notificationdevicecameras (deviceid TEXT NOT NULL, cameraid TEXT NOT NULL, PRIMARY KEY (deviceid, "
                    + "cameraid))",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdevicecameras_cameraid ON notificationdevicecameras (cameraid)",
                    "CREATE TABLE IF NOT EXISTS notificationchannels (id TEXT NOT NULL PRIMARY KEY, name TEXT NOT NULL, type TEXT NOT NULL, url "
                    + "TEXT NOT NULL, topic TEXT NULL, secretencrypted TEXT NULL, secretlastfour TEXT NULL, allcameras INTEGER NOT NULL, motionalerts"
                    + " INTEGER NOT NULL, offlinealerts INTEGER NOT NULL, attachsnapshot INTEGER NOT NULL, lastdeliveredutc TEXT NULL, lastfailureutc"
                    + " TEXT NULL, lastfailure TEXT NULL, lastfailurereason TEXT NULL, active INTEGER NOT NULL, createdutc TEXT NOT NULL, lastupdateutc TEXT NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationchannels_name ON notificationchannels (name)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationchannels_createdutc ON notificationchannels (createdutc)",
                    "CREATE TABLE IF NOT EXISTS notificationchannelcameras (channelid TEXT NOT NULL, cameraid TEXT NOT NULL, PRIMARY KEY "
                    + "(channelid, cameraid))",
                    "CREATE INDEX IF NOT EXISTS idx_notificationchannelcameras_cameraid ON notificationchannelcameras (cameraid)",
                    "CREATE TABLE IF NOT EXISTS notificationdeliveries (id TEXT NOT NULL PRIMARY KEY, eventid TEXT NULL, cameraid TEXT NULL, "
                    + "eventtype TEXT NOT NULL, targettype TEXT NOT NULL, targetid TEXT NOT NULL, sender TEXT NOT NULL, outcome TEXT NOT NULL, "
                    + "statuscode INTEGER NULL, error TEXT NULL, reason TEXT NULL, reasonuntilutc TEXT NULL, attempts INTEGER NOT NULL, durationms INTEGER NOT NULL, createdutc TEXT NOT NULL, "
                    + "lastupdateutc TEXT NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdeliveries_createdutc ON notificationdeliveries (createdutc)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdeliveries_eventid ON notificationdeliveries (eventid)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdeliveries_cameraid ON notificationdeliveries (cameraid)",
                    "CREATE INDEX IF NOT EXISTS idx_notificationdeliveries_targetid ON notificationdeliveries (targetid)"
                })
            };
        }
    }
}
