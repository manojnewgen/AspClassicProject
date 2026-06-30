using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OktaSamlIntegration.Core.Configuration;
using OktaSamlIntegration.Core.Exceptions;
using OktaSamlIntegration.Core.Interfaces;
using OktaSamlIntegration.Core.Models;

namespace OktaSamlIntegration.Infrastructure.Services
{
    public class SamlIdentityProviderService : IIdentityProviderClient
    {
        private readonly SamlSettings _settings;
        private readonly ISamlValidator _samlValidator;
        private readonly ILogger<SamlIdentityProviderService> _logger;

        private const string RequestIdCookieName = "SAML_Request_ID";

        public SamlIdentityProviderService(
            IOptions<SamlSettings> settings,
            ISamlValidator samlValidator,
            ILogger<SamlIdentityProviderService> logger)
        {
            _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
            _samlValidator = samlValidator ?? throw new ArgumentNullException(nameof(samlValidator));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public Task<string> GetLoginUrlAsync(string? relayState)
        {
            _logger.LogInformation("Generating SAML AuthnRequest redirect URL...");

            // 1. Generate unique request ID and timestamp
            string requestId = "_" + Guid.NewGuid().ToString("N");
            string issueInstant = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");

            // 2. Construct AuthnRequest XML
            string authnRequestXml = $@"<samlp:AuthnRequest xmlns:samlp=""urn:oasis:names:tc:SAML:2.0:protocol"" 
                                    xmlns:saml=""urn:oasis:names:tc:SAML:2.0:assertion"" 
                                    ID=""{requestId}"" 
                                    Version=""2.0"" 
                                    IssueInstant=""{issueInstant}"" 
                                    Destination=""{_settings.IdpSingleSignOnUrl}"" 
                                    AssertionConsumerServiceURL=""{_settings.AssertionConsumerServiceUrl}"" 
                                    ProtocolBinding=""urn:oasis:names:tc:SAML:2.0:bindings:HTTP-POST""
                                    ForceAuthn=""true"">
                            <saml:Issuer>{_settings.Audience}</saml:Issuer>
                            <samlp:NameIDPolicy Format=""urn:oasis:names:tc:SAML:1.1:nameid-format:unspecified"" AllowCreate=""true"" />
                        </samlp:AuthnRequest>";

            // 3. Compress (DEFLATE), Base64 encode and URL encode the XML
            string encodedRequest = CompressAndEncodeSamlRequest(authnRequestXml);

            // 4. Build Okta Redirect URL
            var redirectUrlBuilder = new StringBuilder(_settings.IdpSingleSignOnUrl);
            redirectUrlBuilder.Append(_settings.IdpSingleSignOnUrl.Contains("?") ? "&" : "?");
            redirectUrlBuilder.Append("SAMLRequest=").Append(Uri.EscapeDataString(encodedRequest));

            if (!string.IsNullOrEmpty(relayState))
            {
                redirectUrlBuilder.Append("&RelayState=").Append(Uri.EscapeDataString(relayState));
            }

            _logger.LogInformation("AuthnRequest constructed. Request ID: {RequestId}", requestId);
            return Task.FromResult($"{redirectUrlBuilder}|{requestId}");
        }

        public async Task<ExternalUserIdentity> ProcessCallbackAsync(HttpContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            _logger.LogInformation("Processing identity provider callback...");

            // 1. Extract SAMLResponse from POST Form
            if (!context.Request.HasFormContentType || !context.Request.Form.TryGetValue("SAMLResponse", out var samlResponseValues) || samlResponseValues.Count == 0)
            {
                _logger.LogWarning("Callback failed: Missing SAMLResponse form parameter.");
                throw new SamlValidationException("Missing SAMLResponse parameter in POST form.", "MISSING_SAML_RESPONSE");
            }

            string samlResponse = samlResponseValues[0] ?? string.Empty;

            // 2. Retrieve correlation Request ID cookie
            string? originalRequestId = context.Request.Cookies[RequestIdCookieName];
            if (string.IsNullOrEmpty(originalRequestId))
            {
                _logger.LogWarning("Callback failed: Correlation request ID cookie is missing.");
                throw new SamlValidationException("Correlation Request ID cookie is missing. Please restart login.", "MISSING_CORRELATION_COOKIE");
            }

            // Invalidate correlation cookie immediately
            context.Response.Cookies.Delete(RequestIdCookieName);

            // 3. Validate SAML Response
            var validationResult = await _samlValidator.ValidateResponseAsync(samlResponse, originalRequestId);
            if (!validationResult.IsValid || validationResult.Identity == null)
            {
                _logger.LogWarning("Callback validation failed: {Message}", validationResult.ErrorMessage);
                throw new SamlValidationException(validationResult.ErrorMessage, validationResult.ErrorCode, validationResult.Exception);
            }

            // 4. Map claims to agnostic ExternalUserIdentity using claim configurations
            var externalIdentity = MapToExternalIdentity(validationResult.Identity);

            _logger.LogInformation("Agnostic Identity extracted successfully for: '{Identifier}'", externalIdentity.Identifier);
            return externalIdentity;
        }

        public Task<string> GetLogoutUrlAsync(string returnToUrl)
        {
            if (!string.IsNullOrEmpty(_settings.IdpSingleLogoutUrl))
            {
                // Okta session signout endpoint uses 'fromURI', standard SAML SLO uses 'returnTo'
                string paramName = _settings.IdpSingleLogoutUrl.Contains("signout", StringComparison.OrdinalIgnoreCase) ? "fromURI" : "returnTo";
                string sloUrl = $"{_settings.IdpSingleLogoutUrl}?{paramName}={Uri.EscapeDataString(returnToUrl)}";
                return Task.FromResult(sloUrl);
            }

            return Task.FromResult(string.Empty);
        }

        private ExternalUserIdentity MapToExternalIdentity(SamlUserIdentity identity)
        {
            var ext = new ExternalUserIdentity
            {
                Email = identity.Email,
                FirstName = identity.FirstName,
                LastName = identity.LastName,
                Attributes = identity.Attributes
            };

            // Configure dynamic mapping selection based on UserIdentifierSource setting
            switch (_settings.UserIdentifierSource)
            {
                case "NameID":
                    ext.Identifier = identity.NameId;
                    break;
                case "Email":
                    ext.Identifier = identity.Email;
                    break;
                case "EmployeeID":
                    ext.Identifier = identity.GetAttributeValue("employeeId");
                    break;
                case "CustomClaim":
                    ext.Identifier = identity.GetAttributeValue(_settings.CustomClaimName);
                    break;
                default:
                    ext.Identifier = identity.Email;
                    break;
            }

            // Fallback rules
            if (string.IsNullOrEmpty(ext.Identifier))
            {
                ext.Identifier = identity.Email;
            }

            if (string.IsNullOrEmpty(ext.Email))
            {
                ext.Email = identity.Email;
            }

            return ext;
        }

        private string CompressAndEncodeSamlRequest(string authnRequestXml)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(authnRequestXml);
            using (var memoryStream = new MemoryStream())
            {
                using (var deflateStream = new DeflateStream(memoryStream, CompressionMode.Compress, true))
                {
                    deflateStream.Write(bytes, 0, bytes.Length);
                }
                
                byte[] compressedBytes = memoryStream.ToArray();
                return Convert.ToBase64String(compressedBytes);
            }
        }
    }
}
