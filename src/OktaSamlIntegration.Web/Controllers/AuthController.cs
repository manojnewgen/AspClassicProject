using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OktaSamlIntegration.Core.Configuration;
using OktaSamlIntegration.Core.Exceptions;
using OktaSamlIntegration.Core.Interfaces;

namespace OktaSamlIntegration.Web.Controllers
{
    [ApiController]
    [Route("Auth")]
    public class AuthController : ControllerBase
    {
        private readonly SamlSettings _settings;
        private readonly IIdentityProviderClient _identityProviderClient;
        private readonly IUserLookupService _userLookupService;
        private readonly ISessionService _sessionService;
        private readonly ILogger<AuthController> _logger;

        private const string RequestIdCookieName = "SAML_Request_ID";

        public AuthController(
            IOptions<SamlSettings> settings,
            IIdentityProviderClient identityProviderClient,
            IUserLookupService userLookupService,
            ISessionService sessionService,
            ILogger<AuthController> logger)
        {
            _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
            _identityProviderClient = identityProviderClient ?? throw new ArgumentNullException(nameof(identityProviderClient));
            _userLookupService = userLookupService ?? throw new ArgumentNullException(nameof(userLookupService));
            _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Initiates the provider login flow.
        /// </summary>
        [HttpGet("Login")]
        public async Task<IActionResult> Login([FromQuery] string? relayState)
        {
            _logger.LogInformation("Login request started. Redirecting to Identity Provider...");

            // Get redirect login URL and request correlation ID from provider
            string result = await _identityProviderClient.GetLoginUrlAsync(relayState);
            var parts = result.Split('|');
            string redirectUrl = parts[0];
            string requestId = parts[1];

            // Set secure request correlation ID cookie
            var cookieOptions = new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.None, // Required for cross-site post back from Okta
                Expires = DateTime.UtcNow.AddMinutes(15)
            };
            Response.Cookies.Append(RequestIdCookieName, requestId, cookieOptions);

            _logger.LogInformation("Redirecting user to identity provider SSO endpoint. Request correlation ID: {CorrelationId}", requestId);
            return Redirect(redirectUrl);
        }

        /// <summary>
        /// Assertion Consumer Service (ACS) endpoint. The identity provider POSTs back here.
        /// </summary>
        [HttpPost("Callback")]
        [Consumes("application/x-www-form-urlencoded")]
        public async Task<IActionResult> Callback([FromForm] string? RelayState)
        {
            _logger.LogInformation("Callback endpoint hit. Processing response payload...");

            try
            {
                // Process callback, validate signatures/conditions/replays, and extract identity claims
                var externalIdentity = await _identityProviderClient.ProcessCallbackAsync(HttpContext);

                // Look up mapped local user
                var localUser = await _userLookupService.LookupUserAsync(externalIdentity);
                if (localUser == null)
                {
                    _logger.LogWarning("Identity provider authentication succeeded, but local user lookup/onboarding failed for: '{Identifier}'", 
                        externalIdentity.Identifier);
                    return RedirectToAction("AuthError", new { message = "Authentication succeeded, but your account is pending approval or not registered.", code = "USER_NOT_MAPPED" });
                }

                // Create secure single-use token in SQL database
                string token = await _sessionService.CreateSessionAsync(localUser);

                _logger.LogInformation("Session created successfully. Redirecting to Classic ASP with token.");

                string redirectUrl = $"{_settings.ClassicAspBaseUrl.TrimEnd('/')}/LoginCallback.asp?token={token}";
                if (!string.IsNullOrEmpty(RelayState))
                {
                    redirectUrl += $"&RelayState={Uri.EscapeDataString(RelayState)}";
                }
                return Redirect(redirectUrl);
            }
            catch (SamlValidationException ex)
            {
                _logger.LogError(ex, "Authentication validation error: {Message} [Code: {Code}]", ex.Message, ex.ErrorCode);
                return RedirectToAction("AuthError", new { message = ex.Message, code = ex.ErrorCode });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error occurred during authentication callback handling.");
                return RedirectToAction("AuthError", new { message = "An unexpected error occurred during authentication.", code = "UNEXPECTED_CALLBACK_ERROR" });
            }
        }

        /// <summary>
        /// Initiates single logout (SLO). Clears local sessions and redirects to Okta SLO.
        /// </summary>
        [HttpGet("Logout")]
        public async Task<IActionResult> Logout()
        {
            _logger.LogInformation("Logout request started. Destroying local session context...");

            // Destroy local session
            await _sessionService.DestroySessionAsync();

            // Clear all cookies
            foreach (var cookie in Request.Cookies.Keys)
            {
                Response.Cookies.Delete(cookie, new CookieOptions
                {
                    HttpOnly = true,
                    Secure = true,
                    SameSite = SameSiteMode.Lax
                });
            }

            // Redirect back to the Classic ASP Login page after IdP logout completes
            string returnUrl = $"{_settings.ClassicAspBaseUrl.TrimEnd('/')}/Login.asp";

            // Get provider Single Logout redirect URL
            string providerLogoutUrl = await _identityProviderClient.GetLogoutUrlAsync(returnUrl);

            if (!string.IsNullOrEmpty(providerLogoutUrl))
            {
                _logger.LogInformation("Redirecting user to identity provider SLO/Signout endpoint: {Url}", providerLogoutUrl);
                return Redirect(providerLogoutUrl);
            }

            _logger.LogInformation("Single Logout not configured. Redirecting directly to Classic ASP login page.");
            return Redirect(returnUrl);
        }

        [HttpGet("LoggedOut")]
        public IActionResult LoggedOut()
        {
            _logger.LogInformation("User successfully logged out from the identity provider.");
            return Redirect(_settings.RedirectUrlAfterLogout);
        }

        [HttpGet("Error")]
        public IActionResult AuthError([FromQuery] string message, [FromQuery] string code)
        {
            var errorResponse = new
            {
                Title = "Authentication Failed",
                Message = message,
                ErrorCode = code,
                SupportCorrelationId = Guid.NewGuid().ToString("D").Substring(0, 8).ToUpper()
            };

            return StatusCode(StatusCodes.Status401Unauthorized, errorResponse);
        }
    }
}
