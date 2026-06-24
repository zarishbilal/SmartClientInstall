namespace SmartClientApp.Models
{
    /// <summary>
    /// PackageSite
    /// ──────────────────────────────────────────────────────────────────────
    /// PURPOSE:
    ///     Represents one site entry inside a PackageBundle.
    ///     Each row becomes one <Site> block in the generated System.Config XML.
    ///     Maps to the SCPackageSites table in SQL Server.
    /// </summary>
    public class PackageSite
    {
        // ── Primary key ───────────────────────────────────────────────
        public Guid Id { get; set; } = Guid.NewGuid();

        // ── FK to parent bundle ───────────────────────────────────────
        public Guid BundleId { get; set; }

        // ── Auto-generated Guid that goes into <SiteId> in the XML ───
        public Guid SiteId { get; set; } = Guid.NewGuid();

        // ── User inputs ───────────────────────────────────────────────
        public string OrganizationName { get; set; } = string.Empty;
        public string SerialNumber { get; set; } = string.Empty;
        public string EnvironmentInfo { get; set; } = string.Empty;

        // ── Preserves the order sites were entered in the form ────────
        public int SortOrder { get; set; }
    }
}
