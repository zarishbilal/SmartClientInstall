/// <summary>
/// VerifiedEmail.cs
/// ──────────────────────────────────────────────────────────────────────
/// PURPOSE:
///     Represents a verified technician identity by email.
///     Maps directly to the VerifiedEmails table in SQL Server.
/// ──────────────────────────────────────────────────────────────────────
/// </summary>

namespace SmartClientApp.Models
{
    public class VerifiedEmail
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Email { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
