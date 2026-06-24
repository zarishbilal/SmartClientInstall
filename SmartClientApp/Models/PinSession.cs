/// <summary>
/// PinSession.cs
/// ──────────────────────────────────────────────────────────────────────
/// PURPOSE:
///     Represents a PIN that was generated and sent to a technician.
///     Each row is one PIN request. Stores the hashed PIN, who requested
///     it, when it expires, and whether it has been used.
///     Maps directly to the SCPinSessions table in SQL Server.
/// ──────────────────────────────────────────────────────────────────────
/// </summary>

namespace SmartClientApp.Models
{
    public class PinSession
    {
        // ── Primary key, auto generated unique ID for each PIN request ─
        public Guid SessionID { get; set; } = Guid.NewGuid();

        // ── Email address the PIN was sent to ─────────────────────────
        public string TechEmail { get; set; } = string.Empty;

        // ── SN entered by tech, null if email path was used ───────────
        public string? SN { get; set; }

        // ── Hashed PIN, never stored as plain text ────────────────────
        public string PinHash { get; set; } = string.Empty;

        // ── When the PIN was created ──────────────────────────────────
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // ── PIN expires 4 hours after creation ────────────────────────
        public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddHours(4);

        // ── Whether PIN has already been used ─────────────────────────
        public bool Used { get; set; } = false;

        // ── Number of failed verification attempts ────────────────────
        public int Attempts { get; set; } = 0;

        // ── IP address that requested the PIN ─────────────────────────
        public string? IPAddress { get; set; }
    }
}