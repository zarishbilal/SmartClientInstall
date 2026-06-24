using System.Data;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using SmartClientApp.Data;
using SmartClientApp.Models;

namespace SmartClientApp.Services
{
    /// <summary>
    /// PinService
    /// ──────────────────────────────────────────────────────────────────────
    /// PURPOSE:
    ///     Generates, stores, and verifies 6-digit PINs for login.
    ///     Only hashes are stored in SQL, never the raw PIN.
    ///     Uses Dapper for all database access.
    ///
    /// FLOW:
    ///     - CreatePinAsync(): generates PIN, hashes it, stores PinSession row.
    ///     - VerifyPinAsync(): checks expiry, hash match, and increments attempts.
    ///     - ResendPinAsync(): invalidates old PINs and generates a fresh one.
    ///
    /// SECURITY:
    ///     PINs expire after 4 hours.
    /// </summary>
    public class PinService
    {
        private const int PinLength = 6;
        private readonly DapperContext _db;

        public PinService(DapperContext db)
        {
            _db = db;
        }

        /// <summary>
        /// Returns true if an active (unexpired, unused) PIN already exists for the email.
        /// </summary>
        public async Task<bool> HasActivePinAsync(string email)
        {
            using var conn = _db.CreateConnection();
            var count = await conn.ExecuteScalarAsync<int>(
                """
                SELECT COUNT(1) FROM SCPinSessions
                WHERE TechEmail = @Email AND Used = 0 AND ExpiresAt > GETUTCDATE()
                """,
                new { Email = email });
            return count > 0;
        }

        /// <summary>
        /// Invalidates all current active PINs for the email and issues a fresh one.
        /// Used when a tech clicks "Recover your PIN".
        /// </summary>
        public async Task<string> ResendPinAsync(string email)
        {
            using var conn = _db.CreateConnection();
            conn.Open();
            using var tx = conn.BeginTransaction();

            await conn.ExecuteAsync(
                """
                UPDATE SCPinSessions SET Used = 1
                WHERE TechEmail = @Email AND Used = 0 AND ExpiresAt > GETUTCDATE()
                """,
                new { Email = email }, tx);

            await conn.ExecuteAsync(
                """
                INSERT INTO SCAuditLogs (LogID, TechEmail, SN, Action, Success, Timestamp)
                VALUES (@LogID, @Email, NULL, 'PIN_RESENT', 1, GETUTCDATE())
                """,
                new { LogID = Guid.NewGuid(), Email = email }, tx);

            tx.Commit();

            return await CreatePinAsync(email, null);
        }

        /// <summary>
        /// Generates a PIN, stores the hashed copy, and returns the plain PIN.
        /// </summary>
        public async Task<string> CreatePinAsync(string email, string? sn)
        {
            var pin = GeneratePin();
            var pinHash = HashPin(pin);

            using var conn = _db.CreateConnection();
            conn.Open();
            using var tx = conn.BeginTransaction();

            await conn.ExecuteAsync(
                """
                INSERT INTO SCPinSessions (SessionID, TechEmail, SN, PinHash, CreatedAt, ExpiresAt, Used, Attempts)
                VALUES (@SessionID, @TechEmail, @SN, @PinHash, GETUTCDATE(), DATEADD(HOUR, 4, GETUTCDATE()), 0, 0)
                """,
                new { SessionID = Guid.NewGuid(), TechEmail = email, SN = sn, PinHash = pinHash }, tx);

            await conn.ExecuteAsync(
                """
                INSERT INTO SCAuditLogs (LogID, TechEmail, SN, Action, Success, Timestamp)
                VALUES (@LogID, @Email, @SN, 'PIN_CREATED', 1, GETUTCDATE())
                """,
                new { LogID = Guid.NewGuid(), Email = email, SN = sn }, tx);

            tx.Commit();
            return pin;
        }

        /// <summary>
        /// Verifies the PIN for a given email against the most recent session row.
        /// </summary>
        public async Task<(bool Success, string? ErrorMessage, PinSession? Session)> VerifyPinAsync(string email, string pin)
        {
            using var conn = _db.CreateConnection();

            var session = await conn.QueryFirstOrDefaultAsync<PinSession>(
                """
                SELECT TOP 1 * FROM SCPinSessions
                WHERE TechEmail = @Email
                ORDER BY CreatedAt DESC
                """,
                new { Email = email });

            return await ValidateAndMarkUsedAsync(conn, session, pin);
        }

        /// <summary>
        /// Verifies a PIN without an email by matching the hash directly.
        /// Used when the tech enters a PIN on the "already have a PIN" path.
        /// </summary>
        public async Task<(bool Success, string? ErrorMessage, PinSession? Session)> VerifyPinAsync(string pin)
        {
            var pinHash = HashPin(pin);
            using var conn = _db.CreateConnection();

            var session = await conn.QueryFirstOrDefaultAsync<PinSession>(
                """
                SELECT TOP 1 * FROM SCPinSessions
                WHERE PinHash = @PinHash
                ORDER BY CreatedAt DESC
                """,
                new { PinHash = pinHash });

            return await ValidateAndMarkUsedAsync(conn, session, pin);
        }

        // ── Shared validation used by both VerifyPinAsync overloads ──────
        private async Task<(bool, string?, PinSession?)> ValidateAndMarkUsedAsync(
            IDbConnection conn, PinSession? session, string pin)
        {
            if (session is null)
                return (false, "No active PIN session found.", null);

            if (session.ExpiresAt < DateTime.UtcNow)
                return (false, "PIN has expired.", null);

            var pinHash = HashPin(pin);
            if (!string.Equals(session.PinHash, pinHash, StringComparison.Ordinal))
            {
                await conn.ExecuteAsync(
                    "UPDATE SCinSessions SET Attempts = Attempts + 1 WHERE SessionID = @Id",
                    new { Id = session.SessionID });
                return (false, "PIN is invalid.", null);
            }

            await conn.ExecuteAsync(
                """
                INSERT INTO SCAuditLogs (LogID, TechEmail, SN, Action, Success, Timestamp)
                VALUES (@LogID, @Email, @SN, 'PIN_VERIFIED', 1, GETUTCDATE())
                """,
                new { LogID = Guid.NewGuid(), Email = session.TechEmail, SN = session.SN });

            return (true, null, session);
        }

        /// <summary>
        /// Generates a 6-digit numeric PIN.
        /// </summary>
        private static string GeneratePin()
        {
            var randomNumber = RandomNumberGenerator.GetInt32(0, (int)Math.Pow(10, PinLength));
            return randomNumber.ToString($"D{PinLength}");
        }

        /// <summary>
        /// Hashes a PIN using SHA256 so only hashes are stored, never plain text.
        /// </summary>
        private static string HashPin(string pin)
        {
            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(pin));
            return Convert.ToHexString(bytes);
        }
    }
}
