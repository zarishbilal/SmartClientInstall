namespace SmartClientApp.Models
{
    public class PrinterFolder
    {

        public Guid Id { get; set; }

        // ── Only owner can see this folder ──────────────────────────────────
        public string TechEmail { get; set; } = string.Empty;
        // ── User chosen name ────────────────────────────────────────────────
        public string Name { get; set; } = string.Empty;
        // ── File count in the folder ────────────────────────────────────────
        public int FileCount { get; set; }
        // ── Created at ──────────────────────────────────────────────────────
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
