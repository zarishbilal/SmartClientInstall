/// <summary>
/// ActiveSession.cs
/// ──────────────────────────────────────────────────────────────────────
/// PURPOSE:
///     Represents an active authenticated session after a tech successfully
///     verifies their PIN. Stores all session variables that will be
///     carried through the app (tech name, SN, dealership, etc).
///     Maps directly to the ActiveSessions table in SQL Server.
/// ──────────────────────────────────────────────────────────────────────
/// </summary>

namespace SmartClientApp.Models
{
    public class ActiveSession
    {
        // ── Primary key, JWT token issued after PIN verification ───────
        public string SessionToken { get; set; } = string.Empty;

        // ── Tech details fetched from SharePoint on login ──────────────
        public string TechName { get; set; } = string.Empty;
        public string TechEmail { get; set; } = string.Empty;

        // ── Site details fetched from SharePoint on login ──────────────
        public string SN { get; set; } = string.Empty;
        public string Dealership { get; set; } = string.Empty;

        // ── Job date from SharePoint assignment ────────────────────────
        public DateTime JobDate { get; set; }

        // ── Session timestamps ─────────────────────────────────────────
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddHours(4);
        

        // ── IP address that created the session ───────────────────────
        public string? IPAddress { get; set; }

      
    }
}