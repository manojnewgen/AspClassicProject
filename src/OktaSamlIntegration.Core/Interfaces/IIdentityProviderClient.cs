using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using OktaSamlIntegration.Core.Models;

namespace OktaSamlIntegration.Core.Interfaces
{
    public interface IIdentityProviderClient
    {
        Task<string> GetLoginUrlAsync(string? relayState);
        Task<ExternalUserIdentity> ProcessCallbackAsync(HttpContext context);
        Task<string> GetLogoutUrlAsync(string returnToUrl);
    }
}
