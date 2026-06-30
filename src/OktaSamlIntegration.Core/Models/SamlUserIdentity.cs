using System;
using System.Collections.Generic;

namespace OktaSamlIntegration.Core.Models
{
    public class SamlUserIdentity
    {
        public string NameId { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public Dictionary<string, List<string>> Attributes { get; set; } = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        public string GetAttributeValue(string key)
        {
            if (Attributes.TryGetValue(key, out var values) && values.Count > 0)
            {
                return values[0];
            }
            return string.Empty;
        }
    }
}
