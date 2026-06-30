using System.Threading.Tasks;
using OktaSamlIntegration.Core.Models;

namespace OktaSamlIntegration.Core.Interfaces
{
    public interface IUserOnboardingService
    {
        Task<LocalUser?> OnboardUserAsync(ExternalUserIdentity identity);
    }
}
