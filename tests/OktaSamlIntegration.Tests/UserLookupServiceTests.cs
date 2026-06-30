using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using OktaSamlIntegration.Core.Configuration;
using OktaSamlIntegration.Core.Interfaces;
using OktaSamlIntegration.Core.Models;
using OktaSamlIntegration.Infrastructure.Services;
using Xunit;

namespace OktaSamlIntegration.Tests
{
    public class UserLookupServiceTests
    {
        private readonly Mock<IConfiguration> _mockConfig;
        private readonly Mock<IUserOnboardingService> _mockOnboardingService;
        private readonly Mock<ILogger<DefaultUserLookupService>> _mockLogger;

        public UserLookupServiceTests()
        {
            _mockConfig = new Mock<IConfiguration>();
            _mockOnboardingService = new Mock<IUserOnboardingService>();
            _mockLogger = new Mock<ILogger<DefaultUserLookupService>>();
            
            // Set up mock configuration string for LocalDB
            _mockConfig.Setup(c => c.GetSection("ConnectionStrings")["DefaultConnection"])
                       .Returns("Server=(localdb)\\MSSQLLocalDB;Database=PortalDB;Trusted_Connection=True;TrustServerCertificate=True;");
        }

        [Fact]
        public async Task LookupUserAsync_NullIdentity_ThrowsArgumentNullException()
        {
            // Arrange
            var service = new DefaultUserLookupService(_mockConfig.Object, _mockOnboardingService.Object, _mockLogger.Object);

            // Act & Assert
            await Assert.ThrowsAsync<ArgumentNullException>(() => service.LookupUserAsync(null!));
        }

        [Fact]
        public async Task LookupUserAsync_NotMappedNewUser_CallsOnboardingService()
        {
            // Arrange
            var service = new DefaultUserLookupService(_mockConfig.Object, _mockOnboardingService.Object, _mockLogger.Object);
            var extIdentity = new ExternalUserIdentity
            {
                Identifier = "nonexistent_okta_id",
                Email = "newuser@company.com",
                FirstName = "New",
                LastName = "User"
            };

            _mockOnboardingService.Setup(o => o.OnboardUserAsync(extIdentity))
                                  .ReturnsAsync(new LocalUser { UserId = 999, Email = "newuser@company.com", IsActive = true });

            // Act
            var result = await service.LookupUserAsync(extIdentity);

            // Assert
            Assert.NotNull(result);
            Assert.Equal(999, result.UserId);
            _mockOnboardingService.Verify(o => o.OnboardUserAsync(extIdentity), Times.Once);
        }
    }
}
