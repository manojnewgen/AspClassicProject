using System.Threading.Tasks;
using OktaSamlIntegration.Core.Models;

namespace OktaSamlIntegration.Core.Interfaces
{
    public interface ISamlValidator
    {
        Task<SamlValidationResult> ValidateResponseAsync(string base64Response, string expectedInResponseTo);
    }
}
