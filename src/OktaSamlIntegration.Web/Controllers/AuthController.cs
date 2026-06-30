using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OktaSamlIntegration.Core.Configuration;
using OktaSamlIntegration.Core.Exceptions;
using OktaSamlIntegration.Core.Interfaces;
using OktaSamlIntegration.Core.Models;

namespace OktaSamlIntegration.Web.Controllers
{
    [ApiController]
    [Route("Auth")]
    public class AuthController : ControllerBase
    {
        private readonly SamlSettings _settings;
        private readonly IEnumerable<IAuthenticationProvider> _providers;
        private readonly IUserLookupService _userLookupService;
        private readonly ISessionService _sessionService;
        private readonly IUserClassificationService _classificationService;
        private readonly ILogger<AuthController> _logger;

        public AuthController(
            IOptions<SamlSettings> settings,
            IEnumerable<IAuthenticationProvider> providers,
            IUserLookupService userLookupService,
            ISessionService sessionService,
            IUserClassificationService classificationService,
            ILogger<AuthController> logger)
        {
            _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
            _providers = providers ?? throw new ArgumentNullException(nameof(providers));
            _userLookupService = userLookupService ?? throw new ArgumentNullException(nameof(userLookupService));
            _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
            _classificationService = classificationService ?? throw new ArgumentNullException(nameof(classificationService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Initiates the authentication challenge by redirecting immediately to Okta SAML.
        /// </summary>
        [HttpGet("Login")]
        public async Task<IActionResult> Login([FromQuery] string? relayState)
        {
            _logger.LogInformation("Login request received. Redirecting to Okta SAML Identity Provider...");

            // Directly challenge Okta SAML provider (retaining provider abstraction)
            var oktaProvider = _providers.FirstOrDefault(p => p.Name.Equals("Okta", StringComparison.OrdinalIgnoreCase));
            if (oktaProvider == null)
            {
                _logger.LogError("Okta SAML provider is not registered in the system.");
                return StatusCode(StatusCodes.Status500InternalServerError, "Okta SAML provider is not registered.");
            }

            try
            {
                await oktaProvider.ChallengeAsync(HttpContext, relayState ?? "/");
                return new EmptyResult(); // Redirect is handled directly inside the provider
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while initiating Okta SAML challenge.");
                return RedirectToAction("AuthError", new { message = "Failed to redirect to Okta SAML portal.", code = "CHALLENGE_ERROR" });
            }
        }

        /// <summary>
        /// Assertion Consumer Service (ACS) callback. Okta posts back here.
        /// </summary>
        [HttpPost("Callback")]
        [Consumes("application/x-www-form-urlencoded")]
        public async Task<IActionResult> Callback([FromForm] string? RelayState)
        {
            _logger.LogInformation("Okta callback received. Validating SAML assertion...");

            var oktaProvider = _providers.FirstOrDefault(p => p.Name.Equals("Okta", StringComparison.OrdinalIgnoreCase));
            if (oktaProvider == null)
            {
                return BadRequest("Okta SAML provider is not registered.");
            }

            try
            {
                // 1. Process SAML assertion and extract normalized claims
                var authResult = await oktaProvider.HandleCallbackAsync(HttpContext);
                if (!authResult.Succeeded || authResult.Claims == null)
                {
                    _logger.LogWarning("Okta SAML callback authentication failed: {Message}", authResult.ErrorMessage);
                    return RedirectToAction("AuthError", new { message = authResult.ErrorMessage, code = authResult.ErrorCode });
                }

                // 2. Extract groups from claims attributes
                IEnumerable<string> groups = Array.Empty<string>();
                if (authResult.Claims.AdditionalAttributes.TryGetValue("groups", out var groupsStr) && !string.IsNullOrEmpty(groupsStr))
                {
                    groups = groupsStr.Split(',', StringSplitOptions.RemoveEmptyEntries);
                }

                // 3. Resolve derived user classification (Internal vs External)
                string userType = await _classificationService.ResolveUserTypeAsync(groups);

                // 4. Map claims back to local ExternalUserIdentity interface for compatibility with lookup
                var externalIdentity = new ExternalUserIdentity
                {
                    Identifier = authResult.Claims.ExternalIdentifier,
                    Email = authResult.Claims.Email,
                    FirstName = authResult.Claims.FirstName,
                    LastName = authResult.Claims.LastName,
                    Attributes = authResult.Claims.AdditionalAttributes.ToDictionary(
                        kvp => kvp.Key,
                        kvp => new List<string> { kvp.Value },
                        StringComparer.OrdinalIgnoreCase
                    )
                };

                // 5. Look up or onboarding mapped local user
                var localUser = await _userLookupService.LookupUserAsync(externalIdentity);
                if (localUser == null)
                {
                    _logger.LogWarning("Okta authentication succeeded, but local user lookup/onboarding failed for: '{Identifier}'", 
                        externalIdentity.Identifier);
                    return RedirectToAction("AuthError", new { message = "Authentication succeeded, but your account is pending approval or not registered.", code = "USER_NOT_MAPPED" });
                }

                // 6. Generate display name
                string displayName = $"{authResult.Claims.FirstName} {authResult.Claims.LastName}".Trim();
                if (string.IsNullOrEmpty(displayName))
                {
                    displayName = localUser.Username;
                }

                // 7. Register secure session token with derived metadata
                string token = await _sessionService.CreateSessionAsync(localUser, userType, displayName);

                _logger.LogInformation("Authentication successful. Session created for: '{Email}' [UserType: '{UserType}']. Redirecting to Classic ASP callback.", 
                    localUser.Email, userType);

                string redirectUrl = $"{_settings.ClassicAspBaseUrl.TrimEnd('/')}/LoginCallback.asp?token={token}";
                if (!string.IsNullOrEmpty(RelayState))
                {
                    redirectUrl += $"&RelayState={Uri.EscapeDataString(RelayState)}";
                }
                return Redirect(redirectUrl);
            }
            catch (SamlValidationException ex)
            {
                _logger.LogError(ex, "Okta SAML callback validation error: {Message} [Code: {Code}]", ex.Message, ex.ErrorCode);
                return RedirectToAction("AuthError", new { message = ex.Message, code = ex.ErrorCode });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error occurred during Okta SAML callback handling.");
                return RedirectToAction("AuthError", new { message = "An unexpected error occurred during authentication callback validation.", code = "UNEXPECTED_CALLBACK_ERROR" });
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

            if (!string.IsNullOrEmpty(_settings.IdpSingleLogoutUrl))
            {
                string paramName = _settings.IdpSingleLogoutUrl.Contains("signout", StringComparison.OrdinalIgnoreCase) ? "fromURI" : "returnTo";
                string sloUrl = $"{_settings.IdpSingleLogoutUrl}?{paramName}={Uri.EscapeDataString(returnUrl)}";
                _logger.LogInformation("Redirecting user to identity provider SLO/Signout endpoint: {Url}", sloUrl);
                return Redirect(sloUrl);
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
