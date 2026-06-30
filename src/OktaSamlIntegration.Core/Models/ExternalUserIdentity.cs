using System;
using System.Collections.Generic;

namespace OktaSamlIntegration.Core.Models
{
    public class ExternalUserIdentity
    {
        public string Identifier { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public Dictionary<string, List<string>> Attributes { get; set; } = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
    }
}
