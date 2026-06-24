namespace SmartClientApp.Models
{
    /// <summary>
    /// PackageBundle
    /// ──────────────────────────────────────────────────────────────────────
    /// PURPOSE:
    ///     Represents one zip package created by a tech.
    ///     Holds metadata only — the zip is built on-demand at download time.
    ///     Maps to the PackageBundles table in SQL Server.
    /// </summary>
    public class PackageBundle
    {
        // ── Primary key ───────────────────────────────────────────────
        public Guid Id { get; set; } = Guid.NewGuid();

        // ── Who created this package ──────────────────────────────────
        public string TechEmail { get; set; } = string.Empty;

        // ── User-given name → becomes the zip filename ────────────────
        public string Name { get; set; } = string.Empty;

        // ── How many sites are configured inside this package ─────────
        public int SiteCount { get; set; }

        // ── Timestamps ────────────────────────────────────────────────
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // ── Auto-expires 3 days after creation ────────────────────────
        public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddDays(3);

        // ── Navigation: sites loaded separately via PackageService ────
        public List<PackageSite> Sites { get; set; } = new();
    }
}
