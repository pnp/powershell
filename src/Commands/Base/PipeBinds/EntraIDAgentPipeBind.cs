using PnP.PowerShell.Commands.Model.EntraID;
using PnP.PowerShell.Commands.Utilities.REST;
using System;
using System.Linq;

namespace PnP.PowerShell.Commands.Base.PipeBinds
{
    public class EntraIDAgentPipeBind
    {
        private Guid _id;
        private string _name;

        public EntraIDAgentPipeBind(Guid id)
        {
            _id = id;
        }

        public EntraIDAgentPipeBind(AgentUser agent)
        {
            ArgumentNullException.ThrowIfNull(agent);
            _id = Guid.Parse(agent.Id);
        }

        public EntraIDAgentPipeBind(string name)
        {
            if (Guid.TryParse(name, out Guid guid))
            {
                _id = guid;
            }
            else
            {
                _name = name;
            }
        }

        public AgentUser GetAgent(ApiRequestHelper requestHelper)
        {
            if (_id != Guid.Empty)
            {
                var results = requestHelper.Get<RestResultCollection<AgentUser>>($"/v1.0/users/microsoft.graph.agentUser?$filter=id eq '{_id}'");
                if (results != null && results.Items.Any())
                {
                    return results.Items.First();
                }
                else
                {
                    return requestHelper.Get<AgentUser>($"/v1.0/users/microsoft.graph.agentUser/{_id}");
                }
            }

            if (!string.IsNullOrEmpty(_name))
            {
                var results = requestHelper.Get<RestResultCollection<AgentUser>>($"/v1.0/users/microsoft.graph.agentUser?$filter=displayName eq '{_name}'");
                if (results != null && results.Items.Any())
                {
                    return results.Items.First();
                }
            }

            return null;
        }
    }
}