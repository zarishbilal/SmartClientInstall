using Dapper;
using SmartClientApp.Data;
using SmartClientApp.Models;

namespace SmartClientApp.Services
{
    /// <summary>
    /// PackageService
    /// ──────────────────────────────────────────────────────────────────────
    /// PURPOSE:
    ///     Orchestrates the full package lifecycle:
    ///       - Create: generate XML → build zip → save to storage → save to DB
    ///       - List: fetch all packages for a tech (metadata only, no zip)
    ///       - Download: build zip on-demand from stored site data
    ///       - Delete: remove from storage + delete DB rows
    ///       - Sweep: delete all expired packages on startup
    /// </summary>
    public class PackageService
    {
        private readonly DapperContext _db;
        private readonly ZipBuilderService _zipBuilder;
        private readonly IPackageStorage _storage;

        public PackageService(
            DapperContext db,
            ZipBuilderService zipBuilder,
            IPackageStorage storage)
        {
            _db = db;
            _zipBuilder = zipBuilder;
            _storage = storage;
        }

        /// <summary>
        /// Creates a new package: builds the zip, saves to storage, persists metadata to DB.
        /// Returns the new bundle Id.
        /// </summary>
        public async Task<Guid> CreateAsync(
            string techEmail,
            string packageName,
            IList<PackageSite> sites)
        {
            var bundleId = Guid.NewGuid();

            // ── Assign bundle id and sort order to each site ──────────
            for (var i = 0; i < sites.Count; i++)
            {
                sites[i].Id = Guid.NewGuid();
                sites[i].SiteId = Guid.NewGuid();
                sites[i].BundleId = bundleId;
                sites[i].SortOrder = i;
            }

            // ── Build zip in memory ───────────────────────────────────
            var zipBytes = _zipBuilder.Build(sites);

            // ── Save zip to storage (local disk or blob) ──────────────
            var storageKey = await _storage.SaveAsync(bundleId, zipBytes);

            // ── Persist to DB ─────────────────────────────────────────
            using var conn = _db.CreateConnection();
            conn.Open();
            using var tx = conn.BeginTransaction();

            await conn.ExecuteAsync(
                """
                INSERT INTO SCPackageBundles
                    (Id, TechEmail, Name, SiteCount, StorageKey, CreatedAt, ExpiresAt)
                VALUES
                    (@Id, @TechEmail, @Name, @SiteCount, @StorageKey, GETUTCDATE(),
                     DATEADD(DAY, 3, GETUTCDATE()))
                """,
                new
                {
                    Id = bundleId,
                    TechEmail = techEmail,
                    Name = packageName,
                    SiteCount = sites.Count,
                    StorageKey = storageKey
                }, tx);

            foreach (var site in sites)
            {
                await conn.ExecuteAsync(
                    """
                    INSERT INTO SCPackageSites
                        (Id, BundleId, SiteId, OrganizationName, SerialNumber,
                         EnvironmentInfo, SortOrder)
                    VALUES
                        (@Id, @BundleId, @SiteId, @OrganizationName, @SerialNumber,
                         @EnvironmentInfo, @SortOrder)
                    """, site, tx);
            }

            tx.Commit();
            return bundleId;
        }

        /// <summary>
        /// Returns all packages for a tech (metadata only — no zip data).
        /// </summary>
        public async Task<List<PackageBundle>> GetAllAsync(string techEmail)
        {
            using var conn = _db.CreateConnection();
            var bundles = await conn.QueryAsync<PackageBundle>(
                """
                SELECT * FROM SCPackageBundles
                WHERE TechEmail = @Email
                ORDER BY CreatedAt DESC
                """,
                new { Email = techEmail });

            return bundles.ToList();
        }

        /// <summary>
        /// Builds and returns the zip bytes for download.
        /// Rebuilds from stored site data every time — always current with latest templates.
        /// Returns null if the package is not found or is expired.
        /// </summary>
        public async Task<(byte[]? ZipBytes, string? FileName, string? Error)> GetDownloadAsync(
            Guid bundleId, string techEmail)
        {
            using var conn = _db.CreateConnection();

            var bundle = await conn.QueryFirstOrDefaultAsync<PackageBundle>(
                """
                SELECT * FROM SCPackageBundles
                WHERE Id = @Id AND TechEmail = @Email
                """,
                new { Id = bundleId, Email = techEmail });

            if (bundle is null)
                return (null, null, "Package not found.");

            if (bundle.ExpiresAt < DateTime.UtcNow)
                return (null, null, "This package has expired.");

            var sites = (await conn.QueryAsync<PackageSite>(
                """
                SELECT * FROM SCPackageSites
                WHERE BundleId = @BundleId
                ORDER BY SortOrder
                """,
                new { BundleId = bundleId })).ToList();

            var zipBytes = _zipBuilder.Build(sites);
            var fileName = $"{bundle.Name}.zip";

            return (zipBytes, fileName, null);
        }

        /// <summary>
        /// Deletes a package: removes zip from storage + deletes DB rows.
        /// Only deletes packages owned by the requesting tech.
        /// </summary>
        public async Task<bool> DeleteAsync(Guid bundleId, string techEmail)
        {
            using var conn = _db.CreateConnection();

            var storageKey = await conn.ExecuteScalarAsync<string>(
                """
                SELECT StorageKey FROM SCPackageBundles
                WHERE Id = @Id AND TechEmail = @Email
                """,
                new { Id = bundleId, Email = techEmail });

            if (storageKey is null) return false;

            if (!string.IsNullOrEmpty(storageKey))
                await _storage.DeleteAsync(storageKey);

            conn.Open();
            using var tx = conn.BeginTransaction();

            await conn.ExecuteAsync(
                "DELETE FROM SCPackageSites WHERE BundleId = @Id",
                new { Id = bundleId }, tx);

            await conn.ExecuteAsync(
                "DELETE FROM SCPackageBundles WHERE Id = @Id AND TechEmail = @Email",
                new { Id = bundleId, Email = techEmail }, tx);

            tx.Commit();
            return true;
        }

        /// <summary>
        /// Sweeps and deletes all expired packages. Called at startup by SqlInitializer.
        /// </summary>
        public async Task SweepExpiredAsync()
        {
            using var conn = _db.CreateConnection();

            var expiredKeys = (await conn.QueryAsync<string>(
                """
                SELECT StorageKey FROM SCPackageBundles
                WHERE ExpiresAt < GETUTCDATE()
                  AND StorageKey IS NOT NULL
                  AND StorageKey != ''
                """)).ToList();

            if (expiredKeys.Count > 0)
                await _storage.DeleteManyAsync(expiredKeys);

            await conn.ExecuteAsync(
                """
                DELETE FROM SCPackageSites
                WHERE BundleId IN (
                    SELECT Id FROM SCPackageBundles WHERE ExpiresAt < GETUTCDATE()
                );
                DELETE FROM SCPackageBundles WHERE ExpiresAt < GETUTCDATE();
                """);
        }
    }
}
