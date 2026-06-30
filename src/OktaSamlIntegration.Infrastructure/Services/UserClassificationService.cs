using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OktaSamlIntegration.Core.Interfaces;

namespace OktaSamlIntegration.Infrastructure.Services
{
    public class UserClassificationService : IUserClassificationService
    {
        private readonly string _connectionString;
        private readonly ILogger<UserClassificationService> _logger;

        public UserClassificationService(
            IConfiguration configuration,
            ILogger<UserClassificationService> logger)
        {
            if (configuration == null) throw new ArgumentNullException(nameof(configuration));
            _connectionString = configuration.GetConnectionString("DefaultConnection") 
                ?? throw new InvalidOperationException("DefaultConnection connection string is not configured.");
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<string> ResolveUserTypeAsync(IEnumerable<string> groups)
        {
            if (groups == null) return "External";

            var groupList = groups.Where(g => !string.IsNullOrWhiteSpace(g)).Select(g => g.Trim()).ToList();
            if (groupList.Count == 0)
            {
                _logger.LogInformation("No Okta groups provided. Classification defaulted to 'External'.");
                return "External";
            }

            _logger.LogInformation("Resolving user type for groups: [{Groups}]", string.Join(", ", groupList));

            try
            {
                using (var conn = new SqlConnection(_connectionString))
                {
                    await conn.OpenAsync();

                    var queryBuilder = new StringBuilder();
                    queryBuilder.Append("SELECT DISTINCT UserType FROM dbo.OktaGroupMappings WHERE GroupName IN (");

                    using (var cmd = new SqlCommand())
                    {
                        cmd.Connection = conn;

                        for (int i = 0; i < groupList.Count; i++)
                        {
                            string paramName = $"@Group{i}";
                            queryBuilder.Append(i > 0 ? ", " : "").Append(paramName);
                            
                            // Prevent SQL injection by parameterizing group values
                            cmd.Parameters.Add(paramName, SqlDbType.VarChar, 100).Value = groupList[i];
                        }

                        queryBuilder.Append(")");
                        cmd.CommandText = queryBuilder.ToString();

                        bool hasInternal = false;
                        bool hasExternal = false;

                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            while (await reader.ReadAsync())
                            {
                                string userType = reader.GetString(0).Trim();
                                if (userType.Equals("Internal", StringComparison.OrdinalIgnoreCase))
                                {
                                    hasInternal = true;
                                }
                                else if (userType.Equals("External", StringComparison.OrdinalIgnoreCase))
                                {
                                    hasExternal = true;
                                }
                            }
                        }

                        // Corporate rule: membership in any 'Internal' mapping dictates an Internal classification.
                        if (hasInternal)
                        {
                            _logger.LogInformation("User classified as 'Internal' based on corporate group memberships.");
                            return "Internal";
                        }
                        
                        if (hasExternal)
                        {
                            _logger.LogInformation("User classified as 'External' based on mapping rules.");
                            return "External";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Database error during Okta group classification lookup.");
            }

            _logger.LogInformation("No matching group mapping found. Defaulted to 'External'.");
            return "External"; // Default fallback
        }
    }
}
