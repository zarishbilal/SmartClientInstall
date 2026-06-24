namespace SmartClientApp.Services
{
    /// <summary>
    /// SessionState
    /// ──────────────────────────────────────────────────────────────────────
    /// PURPOSE:
    ///     Simple in-memory store for the current authenticated session.
    ///     This is scoped to the user connection and cleared on restart.
    /// </summary>
    public class SessionState
    {
        public const string StorageKey = "smartclient.session";
        
        public string TechEmail { get; set; } = string.Empty;
        public string SessionToken { get; set; } = string.Empty;
        public string SN { get; set; } = string.Empty;
        public DateTime ExpiresAt { get; set; }
        public bool IsAuthenticated => !string.IsNullOrEmpty(SessionToken) &&
        ExpiresAt > DateTime.UtcNow;
        public bool IsExpired => ExpiresAt != default && ExpiresAt <= DateTime.UtcNow;

        public void Clear()
        {
           
            TechEmail = string.Empty;
            SessionToken = string.Empty;
            SN = string.Empty;
            ExpiresAt = default;
        }
    }
}
