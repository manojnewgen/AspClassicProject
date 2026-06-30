using System;
using System.Threading.Tasks;

namespace OktaSamlIntegration.Core.Interfaces
{
    public interface IReplayDetector
    {
        Task<bool> IsReplayAsync(string assertionId, DateTime expiresAt);
    }
}
