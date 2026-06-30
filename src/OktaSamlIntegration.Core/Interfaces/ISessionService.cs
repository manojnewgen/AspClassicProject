using System.Threading.Tasks;
using OktaSamlIntegration.Core.Models;

namespace OktaSamlIntegration.Core.Interfaces
{
    public interface ISessionService
    {
        Task<string> CreateSessionAsync(LocalUser user);
        Task DestroySessionAsync();
    }
}
