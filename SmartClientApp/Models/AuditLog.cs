/// <summary>
/// AuditLog.cs
/// ──────────────────────────────────────────────────────────────────────
/// PURPOSE:
///     Records every significant action in the app for security auditing.
///     Every login attempt, PIN request, PIN verification success or
///     failure gets logged here with timestamp and IP address.
///     Maps directly to the AuditLogs table in SQL Server.
/// ──────────────────────────────────────────────────────────────────────
/// </summary>

namespace SmartClientApp.Models
{
    public class AuditLog
    {
        // ── Primary key, auto generated unique ID for each log entry ───
        public Guid LogID { get; set; } = Guid.NewGuid();

        // ── Who performed the action, null if not yet identified ───────
        public string? TechEmail { get; set; }

        // ── Which SN was involved, null if email path ──────────────────
        public string? SN { get; set; }

        // ── What action was performed ──────────────────────────────────
        // e.g. "PIN_REQUESTED", "PIN_VERIFIED", "PIN_FAILED", "LOGOUT"
        public string Action { get; set; } = string.Empty;

        // ── Whether the action succeeded ──────────────────────────────
        public bool Success { get; set; }

        // ── IP address that performed the action ──────────────────────
        public string? IPAddress { get; set; }

        // ── Any extra details about the action ────────────────────────
        public string? Details { get; set; }

        // ── When the action happened ──────────────────────────────────
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }
}