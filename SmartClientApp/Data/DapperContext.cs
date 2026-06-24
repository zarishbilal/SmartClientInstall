using Microsoft.Data.SqlClient;
using System.Data;

namespace SmartClientApp.Data
{
    /// <summary>
    /// DapperContext
    /// ──────────────────────────────────────────────────────────────────────
    /// PURPOSE:
    ///     Connection factory used by all Dapper-based services.
    ///     Registered as Singleton in Program.cs.
    ///     AppDbContext is kept alongside this, but only for EF migrations.
    /// </summary>
    public class DapperContext
    {
        private readonly string _connectionString;

        public DapperContext(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection string is missing.");
        }

        /// <summary>
        /// Opens and returns a new SQL connection.
        /// Always use inside a 'using' block so the connection is disposed promptly.
        /// </summary>
        public IDbConnection CreateConnection()
            => new SqlConnection(_connectionString);
    }
}
