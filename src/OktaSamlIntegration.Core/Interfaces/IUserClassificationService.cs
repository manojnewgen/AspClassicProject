using System.Collections.Generic;
using System.Threading.Tasks;

namespace OktaSamlIntegration.Core.Interfaces
{
    public interface IUserClassificationService
    {
        /// <summary>
        /// Scans user group memberships against configured mappings and resolves the derived UserType ('Internal' or 'External').
        /// </summary>
        Task<string> ResolveUserTypeAsync(IEnumerable<string> groups);
    }
}
