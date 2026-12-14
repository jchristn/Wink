namespace Wink.Relay.Core.Database.Sqlite.Queries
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
                new SchemaMigration(1, "Initial relay schema", new List<string>
                {
                    "CREATE TABLE IF NOT EXISTS servers (id TEXT NOT NULL PRIMARY KEY, accesskey TEXT NOT NULL, secretencrypted TEXT NULL, "
                    + "secretlastfour TEXT NULL, previoussecretencrypted TEXT NULL, previoussecretexpiresutc TEXT NULL, name TEXT NOT NULL, "
                    + "version TEXT NULL, sourceip TEXT NULL, lastusedutc TEXT NULL, lastsourceip TEXT NULL, active INTEGER NOT NULL, "
                    + "disabledreason TEXT NULL, createdutc TEXT NOT NULL, lastupdateutc TEXT NOT NULL)",
                    "CREATE UNIQUE INDEX IF NOT EXISTS uq_servers_accesskey ON servers (accesskey)",
                    "CREATE INDEX IF NOT EXISTS idx_servers_createdutc ON servers (createdutc)",
                    "CREATE INDEX IF NOT EXISTS idx_servers_name ON servers (name)",
                    "CREATE TABLE IF NOT EXISTS devices (id TEXT NOT NULL PRIMARY KEY, serverid TEXT NOT NULL, platform TEXT NOT NULL, "
                    + "tokenencrypted TEXT NOT NULL, tokenhash TEXT NOT NULL, lastpushutc TEXT NULL, lastfailureutc TEXT NULL, lastfailure TEXT NULL, "
                    + "active INTEGER NOT NULL, createdutc TEXT NOT NULL, lastupdateutc TEXT NOT NULL)",
                    "CREATE UNIQUE INDEX IF NOT EXISTS uq_devices_serverid_tokenhash ON devices (serverid, tokenhash)",
                    "CREATE INDEX IF NOT EXISTS idx_devices_serverid_createdutc ON devices (serverid, createdutc)",
                    "CREATE INDEX IF NOT EXISTS idx_devices_createdutc ON devices (createdutc)",
                    "CREATE TABLE IF NOT EXISTS pushes (id TEXT NOT NULL PRIMARY KEY, serverid TEXT NOT NULL, deviceid TEXT NOT NULL, "
                    + "platform TEXT NOT NULL, outcome TEXT NOT NULL, providerstatus TEXT NULL, providerreason TEXT NULL, ticketid TEXT NULL, "
                    + "receiptcheckedutc TEXT NULL, durationms REAL NOT NULL, createdutc TEXT NOT NULL, lastupdateutc TEXT NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_pushes_createdutc ON pushes (createdutc)",
                    "CREATE INDEX IF NOT EXISTS idx_pushes_serverid_createdutc ON pushes (serverid, createdutc)",
                    "CREATE INDEX IF NOT EXISTS idx_pushes_receipt ON pushes (receiptcheckedutc, createdutc)",
                    "CREATE TABLE IF NOT EXISTS nonces (accesskey TEXT NOT NULL, nonce TEXT NOT NULL, expiresutc TEXT NOT NULL, "
                    + "PRIMARY KEY (accesskey, nonce))",
                    "CREATE INDEX IF NOT EXISTS idx_nonces_expiresutc ON nonces (expiresutc)",
                    "CREATE TABLE IF NOT EXISTS auditrecords (id TEXT NOT NULL PRIMARY KEY, eventtype TEXT NOT NULL, principal TEXT NULL, "
                    + "sourceip TEXT NULL, requestid TEXT NULL, resourceid TEXT NULL, result TEXT NOT NULL, detail TEXT NULL, "
                    + "createdutc TEXT NOT NULL, lastupdateutc TEXT NOT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_auditrecords_createdutc ON auditrecords (createdutc)",
                    "CREATE TABLE IF NOT EXISTS requesthistory (id TEXT NOT NULL PRIMARY KEY, requestid TEXT NULL, principalid TEXT NULL, "
                    + "principalname TEXT NULL, method TEXT NOT NULL, path TEXT NOT NULL, url TEXT NOT NULL, statuscode INTEGER NOT NULL, success "
                    + "INTEGER NOT NULL, durationms REAL NOT NULL, sourceip TEXT NULL, requestcontenttype TEXT NULL, responsecontenttype TEXT NULL, "
                    + "requestbody TEXT NULL, requestbodybytes INTEGER NOT NULL, requestbodytruncated INTEGER NOT NULL, responsebody TEXT NULL, "
                    + "responsebodybytes INTEGER NOT NULL, responsebodytruncated INTEGER NOT NULL, createdutc TEXT NOT NULL, completedutc TEXT NULL)",
                    "CREATE INDEX IF NOT EXISTS idx_requesthistory_createdutc ON requesthistory (createdutc)",
                    "CREATE INDEX IF NOT EXISTS idx_requesthistory_principalid ON requesthistory (principalid)",
                    "CREATE TABLE IF NOT EXISTS requesthistoryheaders (entryid TEXT NOT NULL, direction TEXT NOT NULL, ordinal INTEGER NOT NULL, "
                    + "name TEXT NOT NULL, value TEXT NOT NULL, PRIMARY KEY (entryid, direction, ordinal))"
                })
            };
        }
    }
}
