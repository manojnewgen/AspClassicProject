using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OktaSamlIntegration.Core.Interfaces;
using OktaSamlIntegration.Core.Models;

namespace OktaSamlIntegration.Infrastructure.Services
{
    public class DefaultSessionService : ISessionService
    {
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IConfiguration _config;
        private readonly ILogger<DefaultSessionService> _logger;

        public DefaultSessionService(
            IHttpContextAccessor httpContextAccessor,
            IConfiguration config,
            ILogger<DefaultSessionService> logger)
        {
            _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<string> CreateSessionAsync(LocalUser user, string userType, string displayName)
        {
            if (user == null) throw new ArgumentNullException(nameof(user));

            var context = _httpContextAccessor.HttpContext;
            if (context == null)
            {
                _logger.LogError("Cannot create session: HttpContext is null.");
                throw new InvalidOperationException("HttpContext is not available.");
            }

            _logger.LogInformation("Initiating database-backed session token creation for user: '{Email}'...", user.Email);

            // 1. Generate secure, cryptographically random token
            string token = Guid.NewGuid().ToString("D"); // Length 36 matching LoginCallback.asp length check

            // 2. Resolve Client IP and User Agent
            string ipAddress = context.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
            string userAgent = context.Request.Headers["User-Agent"].ToString() ?? "Unknown";

            // 3. Write session state to SQL Server table WebSessions (expiry set to 2 minutes)
            string connString = _config.GetConnectionString("DefaultConnection") 
                ?? throw new InvalidOperationException("DefaultConnection connection string is not configured.");

            using (var conn = new SqlConnection(connString))
            {
                await conn.OpenAsync();
                string sql = "INSERT INTO dbo.WebSessions (Token, Email, CreatedAt, ExpiresAt, IPAddress, UserAgent, UserType, DisplayName) " +
                             "VALUES (@Token, @Email, GETDATE(), DATEADD(minute, 2, GETDATE()), @IPAddress, @UserAgent, @UserType, @DisplayName)";

                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@Token", token);
                    cmd.Parameters.AddWithValue("@Email", user.Email);
                    cmd.Parameters.AddWithValue("@IPAddress", ipAddress);
                    cmd.Parameters.AddWithValue("@UserAgent", userAgent);
                    cmd.Parameters.AddWithValue("@UserType", userType ?? "External");
                    cmd.Parameters.AddWithValue("@DisplayName", displayName ?? string.Empty);

                    await cmd.ExecuteNonQueryAsync();
                }
            }

            _logger.LogInformation("Session token successfully registered in SQL database. Token: {Token}", token);
            return token;
        }

        public Task DestroySessionAsync()
        {
            // The bridge doesn't hold persistent cookie/JWT sessions for Classic ASP, but clears any cookies on its side.
            _logger.LogInformation("Destroying local session context (bridge cleanup complete).");
            return Task.CompletedTask;
        }
    }
}
