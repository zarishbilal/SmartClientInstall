//using Dapper;
//using SmartClientApp.Data;
//using System.Net.Http.Headers;
//using System.Text;
//using System.Text.Json;

//namespace SmartClientApp.Services
//{
//    public class CheckinService
//    {
//        private readonly DapperContext _db;
//        private readonly IConfiguration _config;
//        private readonly IHttpClientFactory _http;

//        public CheckinService(DapperContext db, IConfiguration config, IHttpClientFactory http)
//        {
//            _db = db;
//            _config = config;
//            _http = http;
//        }

//        /// <summary>
//        /// Saves checkin to SQL and writes to SharePoint list via Graph API.
//        /// </summary>
//        public async Task CheckinAsync(string techEmail, string computerName, string username, string sn)
//        {
//            // ── 1. Save to SQL ────────────────────────────────────────────
//            using var conn = _db.CreateConnection();
//            await conn.ExecuteAsync(
//                """
//                INSERT INTO SCComputerCheckins (Id, TechEmail, ComputerName, Username, SN, CheckedInAt)
//                VALUES (@Id, @TechEmail, @ComputerName, @Username, @SN, GETUTCDATE())
//                """,
//                new { Id = Guid.NewGuid(), TechEmail = techEmail, ComputerName = computerName, Username = username, SN = sn });

//            // ── 2. Write to SharePoint via Graph API ──────────────────────
//            await WriteToSharePointAsync(techEmail, computerName, username, sn);
//        }

//        private async Task WriteToSharePointAsync(string techEmail, string computerName, string username, string sn)
//        {
//            // ── Get access token from Azure AD ────────────────────────────
//            var token = await GetGraphTokenAsync();

//            var siteId = _config["SharePoint:SiteId"];
//            var listId = _config["SharePoint:ListId"];

//            // ── Build the SharePoint list item ────────────────────────────
//            // Column names here must match your SharePoint list column internal names
//            var body = JsonSerializer.Serialize(new
//            {
//                fields = new
//                {
//                    Title = sn,           // SN goes in Title column
//                    TechEmail = techEmail,
//                    ComputerName = computerName,
//                    WindowsUsername = username
//                }
//            });

//            var client = _http.CreateClient();
//            client.DefaultRequestHeaders.Authorization =
//                new AuthenticationHeaderValue("Bearer", token);

//            var url = $"https://graph.microsoft.com/v1.0/sites/{siteId}/lists/{listId}/items";

//            var response = await client.PostAsync(url,
//                new StringContent(body, Encoding.UTF8, "application/json"));

//            if (!response.IsSuccessStatusCode)
//            {
//                var error = await response.Content.ReadAsStringAsync();
//                throw new Exception($"SharePoint write failed: {error}");
//            }
//        }

//        private async Task<string> GetGraphTokenAsync()
//        {
//            // ── Uses client credentials flow (app-to-app, no user login needed) ──
//            var tenantId = _config["AzureAd:TenantId"];
//            var clientId = _config["AzureAd:ClientId"];
//            var clientSecret = _config["AzureAd:ClientSecret"];

//            var client = _http.CreateClient();

//            var body = new FormUrlEncodedContent(new Dictionary<string, string>
//            {
//                ["grant_type"] = "client_credentials",
//                ["client_id"] = clientId!,
//                ["client_secret"] = clientSecret!,
//                ["scope"] = "https://graph.microsoft.com/.default"
//            });

//            var response = await client.PostAsync(
//                $"https://login.microsoftonline.com/{tenantId}/oauth2/v2.0/token", body);

//            var json = await response.Content.ReadAsStringAsync();
//            var doc = JsonDocument.Parse(json);
//            return doc.RootElement.GetProperty("access_token").GetString()!;
//        }
//    }
//}

using Dapper;
using SmartClientApp.Data;

namespace SmartClientApp.Services
{
    public class CheckinService
    {
        private readonly DapperContext _db;

        public CheckinService(DapperContext db)
        {
            _db = db;
        }

        public async Task CheckinAsync(string techEmail, string computerName, string username, string sn)
        {
            using var conn = _db.CreateConnection();
            await conn.ExecuteAsync(
                """
                INSERT INTO SCComputerCheckins (Id, TechEmail, ComputerName, Username, SN, CheckedInAt)
                VALUES (@Id, @TechEmail, @ComputerName, @Username, @SN, GETUTCDATE())
                """,
                new
                {
                    Id = Guid.NewGuid(),
                    TechEmail = techEmail,
                    ComputerName = computerName,
                    Username = username,
                    SN = sn
                });
        }
    }
}