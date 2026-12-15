namespace Wink.Core.Database.Mysql.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// Schema statements for Mysql.
    /// </summary>
    public static class SetupQueries
    {
        /// <summary>
        /// Creates the table that tracks applied migrations.
        /// </summary>
        public const string MigrationTable =
            "CREATE TABLE IF NOT EXISTS schema_migrations (version INT PRIMARY KEY, description VARCHAR(512) NOT NULL, appliedutc DATETIME(6) NOT NULL)";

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
                    + "NULL, isprotected BOOLEAN NOT NULL, createdutc DATETIME(6) NOT NULL, lastupdateutc DATETIME(6) NOT NULL, UNIQUE INDEX "
                    + "uq_users_email (email), INDEX idx_users_createdutc (createdutc))",
                    "CREATE TABLE IF NOT EXISTS credentials (id VARCHAR(64) NOT NULL PRIMARY KEY, userid VARCHAR(64) NOT NULL, name VARCHAR(128) "
                    + "NOT NULL, accesskey VARCHAR(128) NOT NULL, secrethash VARCHAR(256) NULL, secretlastfour VARCHAR(8) NULL, expiresutc "
                    + "DATETIME(6) NULL, lastusedutc DATETIME(6) NULL, active BOOLEAN NOT NULL, isprotected BOOLEAN NOT NULL, createdutc "
                    + "DATETIME(6) NOT NULL, lastupdateutc DATETIME(6) NOT NULL, UNIQUE INDEX uq_credentials_accesskey (accesskey), INDEX "
                    + "idx_credentials_userid (userid), INDEX idx_credentials_createdutc (createdutc), INDEX idx_credentials_name (name))",
                    "CREATE TABLE IF NOT EXISTS authsessions (id VARCHAR(64) NOT NULL PRIMARY KEY, userid VARCHAR(64) NOT NULL, credentialid "
                    + "VARCHAR(64) NULL, principaltype VARCHAR(32) NOT NULL, scheme VARCHAR(32) NOT NULL, sourceip VARCHAR(64) NULL, useragent "
                    + "VARCHAR(512) NULL, expiresutc DATETIME(6) NOT NULL, lastusedutc DATETIME(6) NULL, revokedutc DATETIME(6) NULL, "
                    + "revocationreason VARCHAR(256) NULL, active BOOLEAN NOT NULL, createdutc DATETIME(6) NOT NULL, lastupdateutc DATETIME(6) NOT "
                    + "NULL, INDEX idx_authsessions_userid (userid), INDEX idx_authsessions_expiresutc (expiresutc), INDEX "
                    + "idx_authsessions_createdutc (createdutc))",
                    "CREATE TABLE IF NOT EXISTS auditrecords (id VARCHAR(64) NOT NULL PRIMARY KEY, eventtype VARCHAR(32) NOT NULL, outcome "
                    + "VARCHAR(32) NOT NULL, principaltype VARCHAR(32) NOT NULL, principalid VARCHAR(64) NULL, principalname VARCHAR(256) NULL, "
                    + "resourcetype VARCHAR(32) NOT NULL, operation VARCHAR(32) NOT NULL, resourceid VARCHAR(64) NULL, reason VARCHAR(512) NULL, "
                    + "sourceip VARCHAR(64) NULL, requestid VARCHAR(64) NULL, method VARCHAR(16) NULL, path VARCHAR(1024) NULL, createdutc "
                    + "DATETIME(6) NOT NULL, lastupdateutc DATETIME(6) NOT NULL, INDEX idx_auditrecords_createdutc (createdutc))",
                    "CREATE TABLE IF NOT EXISTS cameras (id VARCHAR(64) NOT NULL PRIMARY KEY, name VARCHAR(128) NOT NULL, location VARCHAR(128) "
                    + "NULL, manufacturer VARCHAR(128) NULL, model VARCHAR(128) NULL, firmwareversion VARCHAR(128) NULL, serialnumber VARCHAR(128) "
                    + "NULL, hostname VARCHAR(256) NULL, detectedhostname VARCHAR(256) NULL, onvifport INT NOT NULL, endpointid VARCHAR(256) NULL, "
                    + "username VARCHAR(128) NULL, passwordencrypted VARCHAR(1024) NULL, mainstreamurl VARCHAR(1024) NULL, substreamurl "
                    + "VARCHAR(1024) NULL, recordingmode VARCHAR(32) NOT NULL, audioenabled BOOLEAN NOT NULL, motionenabled BOOLEAN NOT NULL, "
                    + "motionsensitivity INT NOT NULL, analysisenabled BOOLEAN NOT NULL, status VARCHAR(32) NOT NULL, statusmessage VARCHAR(512) "
                    + "NULL, lastseenutc DATETIME(6) NULL, isnew BOOLEAN NOT NULL, discoveredutc DATETIME(6) NULL, active BOOLEAN NOT NULL, "
                    + "createdutc DATETIME(6) NOT NULL, lastupdateutc DATETIME(6) NOT NULL, INDEX idx_cameras_createdutc (createdutc), INDEX "
                    + "idx_cameras_name (name), INDEX idx_cameras_hostname (hostname))",
                    "CREATE TABLE IF NOT EXISTS recordings (id VARCHAR(64) NOT NULL PRIMARY KEY, cameraid VARCHAR(64) NOT NULL, startutc "
                    + "DATETIME(6) NOT NULL, endutc DATETIME(6) NOT NULL, durationms BIGINT NOT NULL, sizebytes BIGINT NOT NULL, filepath "
                    + "VARCHAR(512) NULL, hasmotion BOOLEAN NOT NULL, createdutc DATETIME(6) NOT NULL, lastupdateutc DATETIME(6) NOT NULL, INDEX "
                    + "idx_recordings_cameraid_startutc (cameraid, startutc), INDEX idx_recordings_startutc (startutc), INDEX "
                    + "idx_recordings_createdutc (createdutc))",
                    "CREATE TABLE IF NOT EXISTS clips (id VARCHAR(64) NOT NULL PRIMARY KEY, cameraid VARCHAR(64) NOT NULL, cameraname "
                    + "VARCHAR(128) NOT NULL, name VARCHAR(128) NOT NULL, startutc DATETIME(6) NOT NULL, endutc DATETIME(6) NOT NULL, durationms "
                    + "BIGINT NOT NULL, sizebytes BIGINT NOT NULL, status VARCHAR(32) NOT NULL, statusmessage VARCHAR(512) NULL, filepath "
                    + "VARCHAR(512) NULL, createdby VARCHAR(256) NULL, createdutc DATETIME(6) NOT NULL, lastupdateutc DATETIME(6) NOT NULL, INDEX "
                    + "idx_clips_cameraid_startutc (cameraid, startutc), INDEX idx_clips_createdutc (createdutc), INDEX idx_clips_name (name), "
                    + "INDEX idx_clips_status (status))",
                    "CREATE TABLE IF NOT EXISTS cameraevents (id VARCHAR(64) NOT NULL PRIMARY KEY, cameraid VARCHAR(64) NOT NULL, eventtype "
                    + "VARCHAR(32) NOT NULL, startutc DATETIME(6) NOT NULL, endutc DATETIME(6) NULL, score DOUBLE NOT NULL, message VARCHAR(512) "
                    + "NULL, snapshotpath VARCHAR(512) NULL, summary LONGTEXT NULL, acknowledged BOOLEAN NOT NULL, acknowledgedutc DATETIME(6) "
                    + "NULL, acknowledgedby VARCHAR(256) NULL, createdutc DATETIME(6) NOT NULL, lastupdateutc DATETIME(6) NOT NULL, INDEX "
                    + "idx_cameraevents_cameraid_startutc (cameraid, startutc), INDEX idx_cameraevents_acknowledged (acknowledged), INDEX "
                    + "idx_cameraevents_createdutc (createdutc))",
                    "CREATE TABLE IF NOT EXISTS aiconnections (id VARCHAR(64) NOT NULL PRIMARY KEY, name VARCHAR(128) NOT NULL, kind VARCHAR(32) "
                    + "NOT NULL, provider VARCHAR(32) NOT NULL, model VARCHAR(256) NULL, active BOOLEAN NOT NULL, fields LONGTEXT NULL, "
                    + "secretsencrypted LONGTEXT NULL, createdutc DATETIME(6) NOT NULL, lastupdateutc DATETIME(6) NOT NULL, INDEX "
                    + "idx_aiconnections_name (name), INDEX idx_aiconnections_createdutc (createdutc))",
                    "CREATE TABLE IF NOT EXISTS requesthistory (id VARCHAR(64) NOT NULL PRIMARY KEY, requestid VARCHAR(64) NULL, principalid "
                    + "VARCHAR(64) NULL, principalname VARCHAR(256) NULL, method VARCHAR(16) NOT NULL, path VARCHAR(1024) NOT NULL, url "
                    + "VARCHAR(2048) NOT NULL, statuscode INT NOT NULL, success BOOLEAN NOT NULL, durationms DOUBLE NOT NULL, sourceip VARCHAR(128) "
                    + "NULL, requestcontenttype VARCHAR(256) NULL, responsecontenttype VARCHAR(256) NULL, requestbody LONGTEXT NULL, "
                    + "requestbodybytes BIGINT NOT NULL, requestbodytruncated BOOLEAN NOT NULL, responsebody LONGTEXT NULL, responsebodybytes "
                    + "BIGINT NOT NULL, responsebodytruncated BOOLEAN NOT NULL, createdutc DATETIME(6) NOT NULL, completedutc DATETIME(6) NULL, "
                    + "INDEX idx_requesthistory_createdutc (createdutc), INDEX idx_requesthistory_principalid (principalid))",
                    "CREATE TABLE IF NOT EXISTS requesthistoryheaders (entryid VARCHAR(64) NOT NULL, direction VARCHAR(16) NOT NULL, ordinal INT "
                    + "NOT NULL, name VARCHAR(256) NOT NULL, value LONGTEXT NOT NULL, PRIMARY KEY (entryid, direction, ordinal))"
                }),
                new SchemaMigration(2, "Public links to clips", new List<string>
                {
                    "ALTER TABLE clips ADD COLUMN sharetoken VARCHAR(64) NULL, ADD COLUMN sharedutc DATETIME(6) NULL, ADD UNIQUE INDEX uq_clips_sharetoken (sharetoken)"
                }),
                new SchemaMigration(3, "Motion areas and keeping video without motion", new List<string>
                {
                    "ALTER TABLE cameras ADD COLUMN motionzones VARCHAR(256) NULL, ADD COLUMN stillretentionhours INT NULL",
                    "ALTER TABLE recordings ADD COLUMN motionwatched BOOLEAN NOT NULL DEFAULT FALSE"
                }),
                new SchemaMigration(4, "Alerts to phones, ntfy, and webhooks", new List<string>
                {
                    "CREATE TABLE IF NOT EXISTS notificationdevices (id VARCHAR(64) NOT NULL PRIMARY KEY, userid VARCHAR(64) NOT NULL, name "
                    + "VARCHAR(128) NOT NULL, platform VARCHAR(32) NOT NULL, pushtokenencrypted LONGTEXT NULL, pushtokenhash VARCHAR(64) NOT NULL, "
                    + "tokenlastfour VARCHAR(8) NULL, appversion VARCHAR(64) NULL, locale VARCHAR(35) NULL, allcameras BOOLEAN NOT NULL, motionalerts"
                    + " BOOLEAN NOT NULL, offlinealerts BOOLEAN NOT NULL, quietstartminute INT NULL, quietendminute INT NULL, pauseduntilutc "
                    + "DATETIME(6) NULL, relaydeviceid VARCHAR(64) NULL, lastdeliveredutc DATETIME(6) NULL, lastfailureutc DATETIME(6) NULL, "
                    + "lastfailure VARCHAR(512) NULL, lastfailurereason VARCHAR(32) NULL, active BOOLEAN NOT NULL, inactivereason VARCHAR(32) NULL, createdutc DATETIME(6) NOT NULL, "
                    + "lastupdateutc DATETIME(6) NOT NULL, UNIQUE INDEX uq_notificationdevices_pushtokenhash (pushtokenhash), INDEX "
                    + "idx_notificationdevices_userid (userid), INDEX idx_notificationdevices_name (name), INDEX idx_notificationdevices_createdutc "
                    + "(createdutc))",
                    "CREATE TABLE IF NOT EXISTS notificationdevicecameras (deviceid VARCHAR(64) NOT NULL, cameraid VARCHAR(64) NOT NULL, PRIMARY "
                    + "KEY (deviceid, cameraid), INDEX idx_notificationdevicecameras_cameraid (cameraid))",
                    "CREATE TABLE IF NOT EXISTS notificationchannels (id VARCHAR(64) NOT NULL PRIMARY KEY, name VARCHAR(128) NOT NULL, type "
                    + "VARCHAR(32) NOT NULL, url VARCHAR(2048) NOT NULL, topic VARCHAR(64) NULL, secretencrypted LONGTEXT NULL, secretlastfour "
                    + "VARCHAR(8) NULL, allcameras BOOLEAN NOT NULL, motionalerts BOOLEAN NOT NULL, offlinealerts BOOLEAN NOT NULL, attachsnapshot "
                    + "BOOLEAN NOT NULL, lastdeliveredutc DATETIME(6) NULL, lastfailureutc DATETIME(6) NULL, lastfailure VARCHAR(512) NULL, lastfailurereason VARCHAR(32) NULL, active "
                    + "BOOLEAN NOT NULL, createdutc DATETIME(6) NOT NULL, lastupdateutc DATETIME(6) NOT NULL, INDEX idx_notificationchannels_name "
                    + "(name), INDEX idx_notificationchannels_createdutc (createdutc))",
                    "CREATE TABLE IF NOT EXISTS notificationchannelcameras (channelid VARCHAR(64) NOT NULL, cameraid VARCHAR(64) NOT NULL, PRIMARY "
                    + "KEY (channelid, cameraid), INDEX idx_notificationchannelcameras_cameraid (cameraid))",
                    "CREATE TABLE IF NOT EXISTS notificationdeliveries (id VARCHAR(64) NOT NULL PRIMARY KEY, eventid VARCHAR(64) NULL, cameraid "
                    + "VARCHAR(64) NULL, eventtype VARCHAR(32) NOT NULL, targettype VARCHAR(32) NOT NULL, targetid VARCHAR(64) NOT NULL, sender "
                    + "VARCHAR(32) NOT NULL, outcome VARCHAR(32) NOT NULL, statuscode INT NULL, error VARCHAR(512) NULL, reason VARCHAR(32) NULL, reasonuntilutc DATETIME(6) NULL, attempts INT NOT NULL, "
                    + "durationms BIGINT NOT NULL, createdutc DATETIME(6) NOT NULL, lastupdateutc DATETIME(6) NOT NULL, INDEX "
                    + "idx_notificationdeliveries_createdutc (createdutc), INDEX idx_notificationdeliveries_eventid (eventid), INDEX "
                    + "idx_notificationdeliveries_cameraid (cameraid), INDEX idx_notificationdeliveries_targetid (targetid))"
                })
            };
        }
    }
}
