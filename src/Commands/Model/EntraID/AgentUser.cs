using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PnP.PowerShell.Commands.Model.EntraID
{
    public class AgentUser
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string GivenName { get; set; }
        public string Surname { get; set; }
        public string Mail { get; set; }
        public string UserPrincipalName { get; set; }

        [JsonPropertyName("@odata.type")]
        public string ODataType { get; set; }

        [JsonExtensionData]
        public IDictionary<string, JsonElement> AdditionalProperties { get; set; }
    }
}