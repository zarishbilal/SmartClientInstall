namespace SmartClientApp.Models
{
    public class PrinterFile
    {
        // ── Primary Key ──────────────────────────────────────────────────
        public Guid Id { get; set; }

        // ── Foreign Key  ─────────────────────────────────────────────────
        public Guid FolderId   { get; set; }

        // ── original name, e.g. "driver.exe" ─────────────────────────────
        public string FileName { get; set; } = string.Empty;

        // ──path/key on disk, e.g. {folderId}/{fileId}_driver.exe  ─────────
        public string StorageKey { get; set; } = string.Empty;

        // ── Created at ───────────────────────────────────────────────────
        public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    }
}
