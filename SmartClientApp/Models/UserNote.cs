/// <summary>
/// UserNote.cs
/// ──────────────────────────────────────────────────────────────────────
/// PURPOSE:
///     Stores per-user notes that are scoped to a tech email.
///     Maps directly to the UserNotes table in SQL Server.
/// </summary>

namespace SmartClientApp.Models
{
    public class UserNote
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string TechEmail { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
