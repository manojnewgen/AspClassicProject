using System.Collections.Generic;

namespace OktaSamlIntegration.Core.Models
{
    public class UserClaims
    {
        public string Email { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string ExternalIdentifier { get; set; } = string.Empty;
        public Dictionary<string, string> AdditionalAttributes { get; set; } = new();
    }
}
