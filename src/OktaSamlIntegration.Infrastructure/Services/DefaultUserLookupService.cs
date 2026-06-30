using System;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OktaSamlIntegration.Core.Interfaces;
using OktaSamlIntegration.Core.Models;

namespace OktaSamlIntegration.Infrastructure.Services
{
    public class DefaultUserLookupService : IUserLookupService
    {
        private readonly IConfiguration _config;
        private readonly IUserOnboardingService _onboardingService;
        private readonly ILogger<DefaultUserLookupService> _logger;

        public DefaultUserLookupService(
            IConfiguration config,
            IUserOnboardingService onboardingService,
            ILogger<DefaultUserLookupService> logger)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _onboardingService = onboardingService ?? throw new ArgumentNullException(nameof(onboardingService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<LocalUser?> LookupUserAsync(ExternalUserIdentity externalIdentity)
        {
            if (externalIdentity == null) throw new ArgumentNullException(nameof(externalIdentity));

            string connString = _config.GetConnectionString("DefaultConnection") 
                ?? throw new InvalidOperationException("DefaultConnection connection string is not configured.");

            _logger.LogInformation("Looking up database user mapping for provider identifier '{Identifier}'...", externalIdentity.Identifier);

            using (var conn = new SqlConnection(connString))
            {
                await conn.OpenAsync();

                // 1. Query mapping table
                string mappingSql = @"
                    SELECT u.UserId, u.Username, u.Email, u.FirstName, u.LastName, u.IsActive, u.CreatedAt
                    FROM dbo.IdentityProviderMapping m
                    JOIN dbo.Users u ON m.LocalUserId = u.UserId
                    WHERE m.ProviderNameID = @ProviderNameID AND u.IsActive = 1";

                using (var cmd = new SqlCommand(mappingSql, conn))
                {
                    cmd.Parameters.AddWithValue("@ProviderNameID", externalIdentity.Identifier);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            _logger.LogInformation("Found active user mapping. UserId: {UserId}", reader.GetInt32(0));
                            return new LocalUser
                            {
                                UserId = reader.GetInt32(0),
                                Username = reader.GetString(1),
                                Email = reader.GetString(2),
                                FirstName = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                                LastName = reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                                IsActive = reader.GetBoolean(5),
                                CreatedAt = reader.GetDateTime(6)
                            };
                        }
                    }
                }

                // 2. Map existing user by email (JIT migration helper if they already exist in dbo.Users)
                _logger.LogInformation("Mapping not found. Attempting to match existing user by email '{Email}'...", externalIdentity.Email);
                string userSql = "SELECT UserId, Username, Email, FirstName, LastName, IsActive, CreatedAt FROM dbo.Users WHERE Email = @Email AND IsActive = 1";
                LocalUser? localUser = null;

                using (var cmd = new SqlCommand(userSql, conn))
                {
                    cmd.Parameters.AddWithValue("@Email", externalIdentity.Email);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            localUser = new LocalUser
                            {
                                UserId = reader.GetInt32(0),
                                Username = reader.GetString(1),
                                Email = reader.GetString(2),
                                FirstName = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                                LastName = reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                                IsActive = reader.GetBoolean(5),
                                CreatedAt = reader.GetDateTime(6)
                            };
                        }
                    }
                }

                if (localUser != null)
                {
                    // Create IdentityProviderMapping record
                    _logger.LogInformation("Found existing user by email. Establishing new mapping in IdentityProviderMapping table for UserId {UserId}...", localUser.UserId);
                    string insertMappingSql = "INSERT INTO dbo.IdentityProviderMapping (LocalUserId, ProviderName, ProviderNameID) VALUES (@LocalUserId, 'Okta', @ProviderNameID)";
                    using (var cmd = new SqlCommand(insertMappingSql, conn))
                    {
                        cmd.Parameters.AddWithValue("@LocalUserId", localUser.UserId);
                        cmd.Parameters.AddWithValue("@ProviderNameID", externalIdentity.Identifier);
                        await cmd.ExecuteNonQueryAsync();
                    }
                    return localUser;
                }
            }

            // 3. Delegate to onboarding service if completely new user
            _logger.LogInformation("No user matched. Delegating to onboarding policy...");
            return await _onboardingService.OnboardUserAsync(externalIdentity);
        }
    }
}
