using System;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OktaSamlIntegration.Core.Configuration;
using OktaSamlIntegration.Core.Interfaces;
using OktaSamlIntegration.Core.Models;

namespace OktaSamlIntegration.Infrastructure.Services
{
    public class DefaultUserOnboardingService : IUserOnboardingService
    {
        private readonly SamlSettings _settings;
        private readonly IConfiguration _config;
        private readonly ILogger<DefaultUserOnboardingService> _logger;

        public DefaultUserOnboardingService(
            IOptions<SamlSettings> settings,
            IConfiguration config,
            ILogger<DefaultUserOnboardingService> logger)
        {
            _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<LocalUser?> OnboardUserAsync(ExternalUserIdentity identity)
        {
            if (identity == null) throw new ArgumentNullException(nameof(identity));

            _logger.LogInformation("Processing onboarding policy '{Policy}' for external user email '{Email}'...", _settings.OnboardingPolicy, identity.Email);

            if (_settings.OnboardingPolicy == OnboardingStrategy.Reject)
            {
                _logger.LogWarning("User onboarding rejected by policy settings.");
                return null;
            }

            string connString = _config.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection connection string is not configured.");

            using (var conn = new SqlConnection(connString))
            {
                await conn.OpenAsync();

                if (_settings.OnboardingPolicy == OnboardingStrategy.BusinessApproval)
                {
                    _logger.LogInformation("Registering user in PendingUserApprovals for administrator review...");
                    
                    // Check if already submitted to prevent duplicates
                    string checkSql = "SELECT COUNT(1) FROM dbo.PendingUserApprovals WHERE ProviderNameID = @ProviderNameID AND Status = 'Pending'";
                    using (var checkCmd = new SqlCommand(checkSql, conn))
                    {
                        checkCmd.Parameters.AddWithValue("@ProviderNameID", identity.Identifier);
                        int count = Convert.ToInt32(await checkCmd.ExecuteScalarAsync());
                        if (count > 0)
                        {
                            _logger.LogInformation("User already has a pending approval request.");
                            return null;
                        }
                    }

                    string insertApprovalSql = @"
                        INSERT INTO dbo.PendingUserApprovals (ProviderName, ProviderNameID, Email, FirstName, LastName, Status)
                        VALUES ('Okta', @ProviderNameID, @Email, @FirstName, @LastName, 'Pending')";

                    using (var cmd = new SqlCommand(insertApprovalSql, conn))
                    {
                        cmd.Parameters.AddWithValue("@ProviderNameID", identity.Identifier);
                        cmd.Parameters.AddWithValue("@Email", identity.Email);
                        cmd.Parameters.AddWithValue("@FirstName", identity.FirstName);
                        cmd.Parameters.AddWithValue("@LastName", identity.LastName);
                        await cmd.ExecuteNonQueryAsync();
                    }

                    _logger.LogInformation("Onboarding registration queued successfully in PendingUserApprovals table.");
                    return null;
                }

                if (_settings.OnboardingPolicy == OnboardingStrategy.AutoCreate)
                {
                    _logger.LogInformation("Automatically provisioning user account and provider mapping...");

                    using (var transaction = conn.BeginTransaction())
                    {
                        try
                        {
                            // Derive username from email (e.g. jdoe@company.com -> jdoe)
                            string username = identity.Email.Split('@')[0];
                            
                            // Check if username is already taken, if so, append random digits
                            string checkUserSql = "SELECT COUNT(1) FROM dbo.Users WHERE Username = @Username";
                            using (var checkCmd = new SqlCommand(checkUserSql, conn, transaction))
                            {
                                checkCmd.Parameters.AddWithValue("@Username", username);
                                int count = Convert.ToInt32(await checkCmd.ExecuteScalarAsync());
                                if (count > 0)
                                {
                                    username += "_" + Guid.NewGuid().ToString("N").Substring(0, 4);
                                }
                            }

                            // Insert into Users
                            string insertUserSql = @"
                                INSERT INTO dbo.Users (Username, Email, FirstName, LastName, IsActive)
                                OUTPUT INSERTED.UserId, INSERTED.CreatedAt
                                VALUES (@Username, @Email, @FirstName, @LastName, 1)";

                            int newUserId;
                            DateTime createdAt;

                            using (var cmd = new SqlCommand(insertUserSql, conn, transaction))
                            {
                                cmd.Parameters.AddWithValue("@Username", username);
                                cmd.Parameters.AddWithValue("@Email", identity.Email);
                                cmd.Parameters.AddWithValue("@FirstName", identity.FirstName);
                                cmd.Parameters.AddWithValue("@LastName", identity.LastName);

                                using (var reader = await cmd.ExecuteReaderAsync())
                                {
                                    if (await reader.ReadAsync())
                                    {
                                        newUserId = reader.GetInt32(0);
                                        createdAt = reader.GetDateTime(1);
                                    }
                                    else
                                    {
                                        throw new InvalidOperationException("Failed to retrieve auto-generated UserId.");
                                    }
                                }
                            }

                            // Insert mapping
                            string insertMappingSql = @"
                                INSERT INTO dbo.IdentityProviderMapping (LocalUserId, ProviderName, ProviderNameID)
                                VALUES (@LocalUserId, 'Okta', @ProviderNameID)";

                            using (var cmd = new SqlCommand(insertMappingSql, conn, transaction))
                            {
                                cmd.Parameters.AddWithValue("@LocalUserId", newUserId);
                                cmd.Parameters.AddWithValue("@ProviderNameID", identity.Identifier);
                                await cmd.ExecuteNonQueryAsync();
                            }

                            transaction.Commit();
                            _logger.LogInformation("JIT provisioning complete. Created UserId: {UserId}", newUserId);

                            return new LocalUser
                            {
                                UserId = newUserId,
                                Username = username,
                                Email = identity.Email,
                                FirstName = identity.FirstName,
                                LastName = identity.LastName,
                                IsActive = true,
                                CreatedAt = createdAt
                            };
                        }
                        catch (Exception ex)
                        {
                            transaction.Rollback();
                            _logger.LogError(ex, "Failed to complete JIT user provisioning. Rolling back transaction.");
                            throw;
                        }
                    }
                }
            }

            return null;
        }
    }
}
