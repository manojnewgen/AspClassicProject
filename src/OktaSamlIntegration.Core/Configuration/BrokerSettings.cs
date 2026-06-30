using System.Collections.Generic;

namespace OktaSamlIntegration.Core.Configuration
{
    public class BrokerSettings
    {
        public string DefaultProvider { get; set; } = "CustomLogin";
        public List<DomainMapping> DomainMappings { get; set; } = new();
    }

    public class DomainMapping
    {
        public string Domain { get; set; } = string.Empty;
        public string Provider { get; set; } = string.Empty;
    }
}
