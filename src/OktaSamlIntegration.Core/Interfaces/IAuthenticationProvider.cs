using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using OktaSamlIntegration.Core.Models;

namespace OktaSamlIntegration.Core.Interfaces
{
    public interface IAuthenticationProvider
    {
        /// <summary>
        /// Unique identifier for the provider (e.g. "Okta", "AzureAD", "CustomLogin")
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Initiates the authentication challenge (redirects to external IdP or loads custom credentials flow)
        /// </summary>
        Task ChallengeAsync(HttpContext context, string relayState);

        /// <summary>
        /// Processes the dynamic authentication callback response
        /// </summary>
        Task<AuthenticationResult> HandleCallbackAsync(HttpContext context);
    }
}
