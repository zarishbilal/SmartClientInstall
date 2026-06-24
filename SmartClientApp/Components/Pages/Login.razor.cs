/// <summary>
/// Login.razor.cs
/// ──────────────────────────────────────────────────────────────────────
/// PURPOSE:
///     Code-behind file for Login.razor. Contains all the C# logic
///     for the login page, keeping the razor file clean HTML only.
///
/// RESPONSIBILITIES:
///     - Validates that tech has entered either SN or email before sending PIN
///     - Calls AuthService to generate and send PIN (TODO)
///     - Calls AuthService to verify entered PIN against stored hash (TODO)
///     - Creates and stores session variables on successful login (TODO)
///     - Handles and displays error and success messages to the user
///
/// FUTURE:
///     - Inject AuthService to handle real PIN generation and verification
///     - Inject NavigationManager to redirect to Dashboard after login
///     - Inject SessionService to store tech session variables
///     - Add rate limiting and lockout logic after failed attempts
/// ──────────────────────────────────────────────────────────────────────
/// </summary>

using Dapper;
using Microsoft.AspNetCore.Components;
using SmartClientApp.Data;
using SmartClientApp.Models;
using SmartClientApp.Services;
using Microsoft.JSInterop;

namespace SmartClientApp.Components.Pages
{
    public partial class Login : ComponentBase
    {
        [Inject] private DapperContext DapperContext { get; set; } = default!;
        [Inject] private PinService PinService { get; set; } = default!;
        
        [Inject] private SessionState SessionState { get; set; } = default!;
        [Inject] private NavigationManager NavigationManager { get; set; } = default!;
        [Inject] private IJSRuntime JSRuntime { get; set; } = default!;

        // ── User input variables bound to the input fields in razor ───
        private string SN = string.Empty;
        private string email = string.Empty;
        private string pin = string.Empty;

        // ── UI state variables to control what is shown on screen ─────
        private bool pinSent = false;
        private bool showRecoverPin = false;

        // ── Feedback message variables shown below the form ───────────
        private string errorMessage = string.Empty;
        private string successMessage = string.Empty;


        /// <summary>
        /// SendPin()
        /// Triggered when tech clicks "Send PIN" button.
        /// Validates that either SN or email is entered,
        /// then calls service to generate and email the PIN.
        /// </summary>
        /// <summary>
        /// Validates input, checks verified email, then creates a PIN session.
        /// The PIN is returned for now (email delivery will replace this later).
        /// </summary>
        private async Task SendPin()
        {
            // ── Clear any previous messages before new attempt ────────
            errorMessage = string.Empty;
            successMessage = string.Empty;

            try
            {
                // ── Validate at least one field is filled ─────────────────
                if (string.IsNullOrEmpty(SN) && string.IsNullOrEmpty(email))
                {
                    errorMessage = "Please enter either a Site SN or your email address.";
                    return;
                }

                // ── Validate both fields are not filled simultaneously ─────
                if (!string.IsNullOrEmpty(SN) && !string.IsNullOrEmpty(email))
                {
                    errorMessage = "Please enter either SN or email, not both.";
                    return;
                }

                if (!string.IsNullOrEmpty(email))
                {
                    using var conn = DapperContext.CreateConnection();

                    var isVerified = await conn.ExecuteScalarAsync<int>(
                        "SELECT COUNT(1) FROM SCVerifiedEmails WHERE IsActive = 1 AND Email = @Email",
                        new { Email = email }) > 0;

                    if (!isVerified)
                    {
                        errorMessage = "Email is not verified.";
                        return;
                    }

                    await conn.ExecuteAsync(
                        """
                        INSERT INTO SCAuditLogs (LogID, TechEmail, SN, Action, Success, Timestamp)
                        VALUES (@LogID, @Email, NULL, 'EMAIL_VERIFIED', 1, GETUTCDATE())
                        """,
                        new { LogID = Guid.NewGuid(), Email = email });

                    if (await PinService.HasActivePinAsync(email))
                    {
                        errorMessage = "You already have an active PIN. Please use your active PIN to sign in.";
                        showRecoverPin = true;
                        pinSent = true;
                        return;
                    }

                    var pinValue = await PinService.CreatePinAsync(email, null);
                    successMessage = $"PIN generated: {pinValue}";
                    pinSent = true;
                    return;
                }
            }
            catch (Exception ex)
            {
                errorMessage = $"Send PIN failed: {ex.Message}";
                return;
            }

            // ── TODO: call AuthService to generate PIN and send email ──
            // if SN path: look up assigned tech in SharePoint, get their email, send PIN
            // if email path: validate email exists in tech roster, send PIN

            // ── Show PIN input field after successful send ─────────────
            pinSent = true;
            successMessage = "PIN sent! Please check your email.";
        }

        /// <summary>
        /// RecoverPin()
        /// Triggered when tech clicks "Recover your PIN".
        /// Invalidates the existing active PIN and issues a fresh one,
        /// then shows it as a success message.
        /// </summary>
        private async Task RecoverPin()
        {
            errorMessage = string.Empty;
            successMessage = string.Empty;
            showRecoverPin = false;

            try
            {
                if (string.IsNullOrEmpty(email))
                {
                    errorMessage = "Email address is required to recover your PIN.";
                    return;
                }

                var newPin = await PinService.ResendPinAsync(email);
                successMessage = $"A new PIN has been sent: {newPin}";
            }
            catch (Exception ex)
            {
                errorMessage = $"PIN recovery failed: {ex.Message}";
            }
        }


        /// <summary>
        /// VerifyPin()
        /// Triggered when tech clicks "Verify PIN" button.
        /// Validates PIN is not empty, then calls service
        /// to verify PIN against stored hash in database.
        /// On success, creates session and redirects to Dashboard.
        /// </summary>
        /// <summary>
        /// Verifies the entered PIN, creates an ActiveSession, and issues a JWT.
        /// </summary>
        private async Task VerifyPin()
        {
            // ── Clear any previous messages before new attempt ────────
            errorMessage = string.Empty;
            successMessage = string.Empty;

            // ── Validate PIN field is not empty ───────────────────────
            if (string.IsNullOrEmpty(pin))
            {
                errorMessage = "Please enter the PIN sent to your email.";
                return;
            }

            // ── Validate PIN is exactly 6 digits ──────────────────────
            if (pin.Length != 6 || !pin.All(char.IsDigit))
            {
                errorMessage = "PIN must be exactly 6 digits.";
                return;
            }

            var result = string.IsNullOrEmpty(email)
                ? await PinService.VerifyPinAsync(pin)
                : await PinService.VerifyPinAsync(email, pin);
            if (!result.Success)
            {
                errorMessage = result.ErrorMessage ?? "PIN verification failed.";
                return;
            }

            var resolvedEmail = result.Session?.TechEmail ?? email;
            if (string.IsNullOrEmpty(resolvedEmail))
            {
                errorMessage = "Email could not be resolved for this PIN.";
                return;
            }

            var session = new ActiveSession
            {
                SessionToken = Guid.NewGuid().ToString("N"),
                TechEmail = resolvedEmail,
                TechName = string.Empty,
                SN = result.Session?.SN ?? string.Empty,
                Dealership = string.Empty,
                JobDate = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddHours(4),
            };

            using var conn = DapperContext.CreateConnection();
            conn.Open();
            using var tx = conn.BeginTransaction();

            await conn.ExecuteAsync(
                """
                INSERT INTO SCActiveSessions
                    (SessionToken, TechEmail, TechName, SN, Dealership, JobDate, CreatedAt, ExpiresAt)
                VALUES
                    (@SessionToken, @TechEmail, @TechName, @SN, @Dealership, @JobDate, @CreatedAt, @ExpiresAt)
                """,
                session, tx);

            await conn.ExecuteAsync(
                """
                INSERT INTO SCAuditLogs (LogID, TechEmail, SN, Action, Success, Details, Timestamp)
                VALUES (@LogID, @Email, @SN, 'SESSION_CREATED', 1, 'SESSION_CREATED', GETUTCDATE())
                """,
                new { LogID = Guid.NewGuid(), Email = resolvedEmail, SN = session.SN }, tx);

            tx.Commit();

           
            SessionState.TechEmail = resolvedEmail;
            SessionState.SessionToken = session.SessionToken;
            SessionState.SN = session.SN;
            SessionState.ExpiresAt = session.ExpiresAt;

            await JSRuntime.InvokeVoidAsync("sessionStore.set", SessionState.StorageKey, new
            {
               
                TechEmail = resolvedEmail,
                SessionState.SessionToken,
                SessionState.SN,
                SessionState.ExpiresAt
            });

            successMessage = "PIN verified. Redirecting to dashboard...";
            NavigationManager.NavigateTo("/dashboard");
        }

        protected override void OnInitialized()
        {
            if (SessionState.IsExpired)
            {
                SessionState.Clear();
            }
        }
    }
}