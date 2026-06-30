using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using OktaSamlIntegration.Infrastructure.Services;
using Xunit;

namespace OktaSamlIntegration.Tests
{
    public class UserClassificationServiceTests
    {
        [Fact]
        public async Task ResolveUserTypeAsync_WithVariousGroups_ReturnsCorrectClassification()
        {
            // Arrange
            var inMemorySettings = new Dictionary<string, string> {
                {"ConnectionStrings:DefaultConnection", "Server=(localdb)\\MSSQLLocalDB;Database=PortalDB;Trusted_Connection=True;TrustServerCertificate=True;"}
            };

            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(inMemorySettings)
                .Build();

            var mockLogger = new Mock<ILogger<UserClassificationService>>();
            var service = new UserClassificationService(configuration, mockLogger.Object);

            // Act & Assert
            // 1. Resolve for 'Employees' group (mapped as Internal)
            string type1 = await service.ResolveUserTypeAsync(new[] { "Employees" });
            Assert.Equal("Internal", type1);

            // 2. Resolve for 'Vendors' group (mapped as External)
            string type2 = await service.ResolveUserTypeAsync(new[] { "Vendors" });
            Assert.Equal("External", type2);

            // 3. Resolve for empty group list (defaults to External)
            string type3 = await service.ResolveUserTypeAsync(Array.Empty<string>());
            Assert.Equal("External", type3);

            // 4. Resolve for multiple groups prioritizing Internal access
            string type4 = await service.ResolveUserTypeAsync(new[] { "Vendors", "HR" });
            Assert.Equal("Internal", type4);
        }
    }
}
