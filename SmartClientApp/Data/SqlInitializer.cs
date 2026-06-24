using Dapper;
using SmartClientApp.Services;

namespace SmartClientApp.Data
{
    /// <summary>
    /// SqlInitializer
    /// Runs on startup: creates all tables with IF NOT EXISTS guards,
    /// seeds VerifiedEmails from appsettings.json, and sweeps expired packages.
    /// </summary>
    public static class SqlInitializer
    {
        public static async Task InitializeAsync(
            DapperContext db,
            IConfiguration configuration,
            PackageService packageService)
        {
            using var conn = db.CreateConnection();
            conn.Open();

            await conn.ExecuteAsync(
                """
                IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SCActiveSessions')
                CREATE TABLE SCActiveSessions (
                    SessionToken  NVARCHAR(450)  NOT NULL PRIMARY KEY,
                    TechName      NVARCHAR(MAX)  NOT NULL,
                    TechEmail     NVARCHAR(MAX)  NOT NULL,
                    SN            NVARCHAR(MAX)  NOT NULL,
                    Dealership    NVARCHAR(MAX)  NOT NULL,
                    JobDate       DATETIME2      NOT NULL,
                    CreatedAt     DATETIME2      NOT NULL,
                    ExpiresAt     DATETIME2      NOT NULL,
                    IPAddress     NVARCHAR(MAX)  NULL
                );
                """);

            await conn.ExecuteAsync(
                """
                IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SCAuditLogs')
                CREATE TABLE SCAuditLogs (
                    LogID      UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
                    TechEmail  NVARCHAR(MAX)     NULL,
                    SN         NVARCHAR(MAX)     NULL,
                    Action     NVARCHAR(MAX)     NOT NULL,
                    Success    BIT               NOT NULL,
                    IPAddress  NVARCHAR(MAX)     NULL,
                    Details    NVARCHAR(MAX)     NULL,
                    Timestamp  DATETIME2         NOT NULL
                );
                """);

            await conn.ExecuteAsync(
                """
                IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SCPinSessions')
                CREATE TABLE SCPinSessions (
                    SessionID  UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
                    TechEmail  NVARCHAR(MAX)     NOT NULL,
                    SN         NVARCHAR(MAX)     NULL,
                    PinHash    NVARCHAR(MAX)     NOT NULL,
                    CreatedAt  DATETIME2         NOT NULL,
                    ExpiresAt  DATETIME2         NOT NULL,
                    Used       BIT               NOT NULL,
                    Attempts   INT               NOT NULL,
                    IPAddress  NVARCHAR(MAX)     NULL
                );
                """);

          

            await conn.ExecuteAsync(
                """
                IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SCVerifiedEmails')
                BEGIN
                    CREATE TABLE SCVerifiedEmails (
                        Id        UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
                        Email     NVARCHAR(450)     NOT NULL,
                        IsActive  BIT               NOT NULL,
                        CreatedAt DATETIME2         NOT NULL
                    );
                    CREATE UNIQUE INDEX IX_SCVerifiedEmails_Email ON SCVerifiedEmails (Email);
                END
                """);

            await conn.ExecuteAsync(
                """
                IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SCPackageBundles')
                BEGIN
                    CREATE TABLE SCPackageBundles (
                        Id          UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
                        TechEmail   NVARCHAR(450)     NOT NULL,
                        Name        NVARCHAR(450)     NOT NULL,
                        SiteCount   INT               NOT NULL,
                        StorageKey  NVARCHAR(450)     NULL,
                        CreatedAt   DATETIME2         NOT NULL,
                        ExpiresAt   DATETIME2         NOT NULL
                    );
                    CREATE INDEX IX_SCPackageBundles_TechEmail ON SCPackageBundles (TechEmail);
                END
                """);

            await conn.ExecuteAsync(
                """
                IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SCPackageSites')
                BEGIN
                    CREATE TABLE SCPackageSites (
                        Id               UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
                        BundleId         UNIQUEIDENTIFIER  NOT NULL,
                        SiteId           UNIQUEIDENTIFIER  NOT NULL,
                        OrganizationName NVARCHAR(MAX)     NOT NULL,
                        SerialNumber     NVARCHAR(MAX)     NOT NULL,
                        EnvironmentInfo  NVARCHAR(MAX)     NOT NULL,
                        SortOrder        INT               NOT NULL
                    );
                    CREATE INDEX IX_SCPackageSites_BundleId ON SCPackageSites (BundleId);
                END
                """);

            await conn.ExecuteAsync(
                """
                IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SCPrinterFolder')
                BEGIN
                    CREATE TABLE SCPrinterFolder (
                        ID           UNIQUEIDENTIFIER  NOT NULL  PRIMARY KEY,
                        TechEmail    NVARCHAR(450)     NOT NULL,
                        Name         NVARCHAR(MAX)     NOT NULL,
                        FileCount    INT               NOT NULL,
                        CreatedAt    DATETIME2         NOT NULL
                    );
                    CREATE INDEX IX_SCPrinterFolder_TechEmail ON SCPrinterFolder (TechEmail);
                END
                """);

            await conn.ExecuteAsync(
             """
                IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SCPrinterFile')
                BEGIN
                CREATE TABLE SCPrinterFile (
                    
                    ID           UNIQUEIDENTIFIER  NOT NULL Primary Key,
                    FolderId     UNIQUEIDENTIFIER  NOT NULL,
                    FileName     NVARCHAR(MAX)     NOT NULL,
                    StorageKey   NVARCHAR(MAX)     NOT NULL,
                    uploadedAt   DATETIME2         NOT NULL


                ); 
                Create INDEX IX_SCPrinterFile_FolderId ON SCPrinterFile (FolderId);
                END
                """);
            await conn.ExecuteAsync(
            """
                IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SCComputerCheckins')
                
                CREATE TABLE SCComputerCheckins (

                    
                    Id            UNIQUEIDENTIFIER NOT NULL,
                    TechEmail     NVARCHAR(200)    NOT NULL,
                    ComputerName  NVARCHAR(200)    NOT NULL,
                    Username      NVARCHAR(200)    NOT NULL,
                    SN            NVARCHAR(100)    NOT NULL,
                    CheckedInAt   DATETIME2        NOT NULL,
                    CONSTRAINT    PK_SCComputerCheckins PRIMARY KEY (Id)
                );                          
                """);

            // Seed VerifiedEmails
            var count = await conn.ExecuteScalarAsync<int>(
                "SELECT COUNT(1) FROM SCVerifiedEmails");

            if (count == 0)
            {
                var emails = configuration
                    .GetSection("SeedSCVerifiedEmails")
                    .Get<string[]>() ?? Array.Empty<string>();

                foreach (var email in emails)
                {
                    await conn.ExecuteAsync(
                        """
                        INSERT INTO SCVerifiedEmails (Id, Email, IsActive, CreatedAt)
                        VALUES (@Id, @Email, 1, GETUTCDATE())
                        """,
                        new { Id = Guid.NewGuid(), Email = email });
                }
            }

            // Sweep expired packages on every startup
            await packageService.SweepExpiredAsync();
        }
    }
}
