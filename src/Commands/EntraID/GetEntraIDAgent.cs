using PnP.PowerShell.Commands.Attributes;
using PnP.PowerShell.Commands.Base;
using PnP.PowerShell.Commands.Base.PipeBinds;
using PnP.PowerShell.Commands.Model.EntraID;
using System.Collections.Generic;
using System.Management.Automation;

namespace PnP.PowerShell.Commands.EntraID
{
    [Cmdlet(VerbsCommon.Get, "PnPEntraIDAgent")]
    [RequiredApiDelegatedOrApplicationPermissions("graph/User.ReadBasic.All")]
    [RequiredApiDelegatedOrApplicationPermissions("graph/Directory.Read.All")]
    [RequiredApiDelegatedOrApplicationPermissions("graph/Directory.ReadWrite.All")]
    [RequiredApiDelegatedOrApplicationPermissions("graph/User.Read.All")]
    [RequiredApiDelegatedOrApplicationPermissions("graph/User.ReadWrite.All")]
    [OutputType(typeof(AgentUser))] 
    public class GetAgent : PnPGraphCmdlet
    {
        [Parameter(Mandatory = false, ValueFromPipeline = true)]
        public EntraIDAgentPipeBind Identity;

        protected override void ExecuteCmdlet()
        {
            if (ParameterSpecified(nameof(Identity)))
            {
                var agent = Identity.GetAgent(GraphRequestHelper);
                if (agent != null)
                {
                    WriteObject(agent);
                }
            }
            else
            {
                var agents = GraphRequestHelper.GetResultCollection<AgentUser>("/v1.0/users/microsoft.graph.agentUser");
                WriteObject(agents, true);
            }
        }
    }
}