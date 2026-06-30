using System;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OktaSamlIntegration.Core.Interfaces;

namespace OktaSamlIntegration.Infrastructure.Services
{
    public class MemoryCacheReplayDetector : IReplayDetector
    {
        private readonly IConfiguration _config;
        private readonly ILogger<MemoryCacheReplayDetector> _logger;

        public MemoryCacheReplayDetector(IConfiguration config, ILogger<MemoryCacheReplayDetector> logger)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<bool> IsReplayAsync(string assertionId, DateTime expiresAt)
        {
            if (string.IsNullOrEmpty(assertionId)) return true;

            string connString = _config.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection connection string is not configured.");

            try
            {
                using (var conn = new SqlConnection(connString))
                {
                    await conn.OpenAsync();
                    
                    // Attempt to insert the assertion ID into the database replay cache.
                    // If it already exists, the primary key constraint will throw a SqlException.
                    string sql = "INSERT INTO dbo.SAMLReplayCache (AssertionId, ExpiresAt) VALUES (@AssertionId, @ExpiresAt)";
                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@AssertionId", assertionId);
                        cmd.Parameters.AddWithValue("@ExpiresAt", expiresAt);
                        await cmd.ExecuteNonQueryAsync();
                    }
                }
                
                // Successfully inserted, meaning it was not a replay.
                return false;
            }
            catch (SqlException ex) when (ex.Number == 2627) // Unique constraint / Primary key violation
            {
                _logger.LogWarning("SAML Replay attack detected for assertion ID: {AssertionId}", assertionId);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to perform SAML assertion replay check in database cache.");
                throw;
            }
        }
    }
}
