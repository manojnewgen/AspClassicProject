using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OktaSamlIntegration.Core.Configuration;
using OktaSamlIntegration.Core.Exceptions;
using OktaSamlIntegration.Core.Interfaces;
using OktaSamlIntegration.Core.Models;

namespace OktaSamlIntegration.Infrastructure.Providers
{
    public class OktaSamlProvider : IAuthenticationProvider
    {
        public string Name => "Okta";

        private readonly SamlSettings _settings;
        private readonly ISamlValidator _samlValidator;
        private readonly ILogger<OktaSamlProvider> _logger;

        private const string RequestIdCookieName = "SAML_Request_ID";

        public OktaSamlProvider(
            IOptions<SamlSettings> settings,
            ISamlValidator samlValidator,
            ILogger<OktaSamlProvider> logger)
        {
            _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
            _samlValidator = samlValidator ?? throw new ArgumentNullException(nameof(samlValidator));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public Task ChallengeAsync(HttpContext context, string relayState)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            _logger.LogInformation("OktaSamlProvider initiating authentication challenge...");

            // 1. Generate unique request ID and timestamp
            string requestId = "_" + Guid.NewGuid().ToString("N");
            string issueInstant = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");

            // 2. Append request correlation cookie
            var cookieOptions = new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.None, // Required for cross-site post back from Okta
                Expires = DateTime.UtcNow.AddMinutes(15)
            };
            context.Response.Cookies.Append(RequestIdCookieName, requestId, cookieOptions);

            // 3. Construct AuthnRequest XML with ForceAuthn="true"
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

            // 4. Compress, Base64 encode the request XML
            string encodedRequest = CompressAndEncodeSamlRequest(authnRequestXml);

            // 5. Build Okta Redirect URL
            var redirectUrlBuilder = new StringBuilder(_settings.IdpSingleSignOnUrl);
            redirectUrlBuilder.Append(_settings.IdpSingleSignOnUrl.Contains("?") ? "&" : "?");
            redirectUrlBuilder.Append("SAMLRequest=").Append(Uri.EscapeDataString(encodedRequest));

            if (!string.IsNullOrEmpty(relayState))
            {
                redirectUrlBuilder.Append("&RelayState=").Append(Uri.EscapeDataString(relayState));
            }

            _logger.LogInformation("Redirecting browser to Okta. Request ID: {RequestId}", requestId);
            context.Response.Redirect(redirectUrlBuilder.ToString());
            return Task.CompletedTask;
        }

        public async Task<AuthenticationResult> HandleCallbackAsync(HttpContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            _logger.LogInformation("OktaSamlProvider processing callback payload...");

            // 1. Extract SAMLResponse from POST Form
            if (!context.Request.HasFormContentType || !context.Request.Form.TryGetValue("SAMLResponse", out var samlResponseValues) || samlResponseValues.Count == 0)
            {
                _logger.LogWarning("Callback validation failed: Missing SAMLResponse form field.");
                return AuthenticationResult.Failure("Missing SAMLResponse parameter in POST form.", "MISSING_SAML_RESPONSE");
            }

            string samlResponse = samlResponseValues[0] ?? string.Empty;

            // 2. Retrieve correlation Request ID cookie
            string? originalRequestId = context.Request.Cookies[RequestIdCookieName];
            if (string.IsNullOrEmpty(originalRequestId))
            {
                _logger.LogWarning("Callback validation failed: Correlation Request ID cookie missing.");
                return AuthenticationResult.Failure("Correlation Request ID cookie is missing. Please restart login.", "MISSING_CORRELATION_COOKIE");
            }

            // Invalidate correlation cookie immediately
            context.Response.Cookies.Delete(RequestIdCookieName);

            // 3. Validate SAML Response
            var validationResult = await _samlValidator.ValidateResponseAsync(samlResponse, originalRequestId);
            if (!validationResult.IsValid || validationResult.Identity == null)
            {
                _logger.LogWarning("SAML validation failed: {ErrorMessage}", validationResult.ErrorMessage);
                return AuthenticationResult.Failure(validationResult.ErrorMessage, validationResult.ErrorCode);
            }

            // 4. Map into common UserClaims model
            var claims = new UserClaims
            {
                Email = validationResult.Identity.Email,
                FirstName = validationResult.Identity.FirstName,
                LastName = validationResult.Identity.LastName,
                ExternalIdentifier = ResolveExternalIdentifier(validationResult.Identity)
            };

            foreach (var attr in validationResult.Identity.Attributes)
            {
                claims.AdditionalAttributes[attr.Key] = string.Join(",", attr.Value);
            }

            _logger.LogInformation("OktaSamlProvider successfully authenticated user: {Email}", claims.Email);
            return AuthenticationResult.Success(claims);
        }

        private string ResolveExternalIdentifier(SamlUserIdentity identity)
        {
            string identifier;
            switch (_settings.UserIdentifierSource)
            {
                case "NameID":
                    identifier = identity.NameId;
                    break;
                case "Email":
                    identifier = identity.Email;
                    break;
                case "EmployeeID":
                    identifier = identity.GetAttributeValue("employeeId");
                    break;
                case "CustomClaim":
                    identifier = identity.GetAttributeValue(_settings.CustomClaimName);
                    break;
                default:
                    identifier = identity.Email;
                    break;
            }

            return string.IsNullOrEmpty(identifier) ? identity.Email : identifier;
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
