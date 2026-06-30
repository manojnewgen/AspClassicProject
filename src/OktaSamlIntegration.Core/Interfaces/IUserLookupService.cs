using System.Threading.Tasks;
using OktaSamlIntegration.Core.Models;

namespace OktaSamlIntegration.Core.Interfaces
{
    public interface IUserLookupService
    {
        Task<LocalUser?> LookupUserAsync(ExternalUserIdentity externalIdentity);
    }
}
