using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using OktaSamlIntegration.Core.Configuration;
using OktaSamlIntegration.Core.Interfaces;
using OktaSamlIntegration.Core.Models;
using OktaSamlIntegration.Infrastructure.Services;
using Xunit;

namespace OktaSamlIntegration.Tests
{
    public class SamlValidatorTests
    {
        private readonly Mock<IReplayDetector> _mockReplayDetector;
        private readonly Mock<ILogger<SamlValidator>> _mockLogger;
        private readonly SamlSettings _settings;

        public SamlValidatorTests()
        {
            _mockReplayDetector = new Mock<IReplayDetector>();
            _mockLogger = new Mock<ILogger<SamlValidator>>();
            _settings = new SamlSettings
            {
                Issuer = "http://www.okta.com/exk123456",
                Audience = "http://localhost:5098/saml/metadata",
                ClockSkewSeconds = 300,
                EmailClaimName = "email"
            };
        }

        [Fact]
        public async Task ValidateResponseAsync_EmptyResponse_ReturnsFailure()
        {
            // Arrange
            var options = Options.Create(_settings);
            var validator = new SamlValidator(options, _mockReplayDetector.Object, _mockLogger.Object);

            // Act
            var result = await validator.ValidateResponseAsync("", "some-request-id");

            // Assert
            Assert.False(result.IsValid);
            Assert.Equal("EMPTY_RESPONSE", result.ErrorCode);
        }

        [Fact]
        public async Task ValidateResponseAsync_MalformedXml_ReturnsFailure()
        {
            // Arrange
            var options = Options.Create(_settings);
            var validator = new SamlValidator(options, _mockReplayDetector.Object, _mockLogger.Object);
            string base64Malformed = Convert.ToBase64String(Encoding.UTF8.GetBytes("<MalformedXml>..."));

            // Act
            var result = await validator.ValidateResponseAsync(base64Malformed, "some-request-id");

            // Assert
            Assert.False(result.IsValid);
            Assert.Equal("MALFORMED_XML", result.ErrorCode);
        }
    }
}
