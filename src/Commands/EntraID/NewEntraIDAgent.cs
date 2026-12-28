using PnP.PowerShell.Commands.Attributes;
using PnP.PowerShell.Commands.Base;
using PnP.PowerShell.Commands.Base.PipeBinds;
using PnP.PowerShell.Commands.Model.EntraID;
using System;
using System.Collections.Generic;
using System.Management.Automation;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace PnP.PowerShell.Commands.EntraID
{
    [Cmdlet(VerbsCommon.New, "PnPEntraIDAgent")]
    [RequiredApiDelegatedOrApplicationPermissions("graph/AgentIdUser.ReadWrite.IdentityParentedBy")]
    [OutputType(typeof(AgentUser))]
    public class NewEntraIDAgent : PnPGraphCmdlet
    {
        [Parameter(Mandatory = false)]
        public bool AccountEnabled = true;

        [Parameter(Mandatory = true)]
        public string DisplayName;

        [Parameter(Mandatory = true)]
        public string MailNickname;

        [Parameter(Mandatory = true)]
        public string UserPrincipalName;

        [Parameter(Mandatory = true)]
        public Guid IdentityParentId;

        protected override void ExecuteCmdlet()
        {
            if (MailNickname.Contains(" "))
            {
                throw new ArgumentException("MailNickname cannot contain spaces.");
            }

            var escapedMailNickname = MailNickname.Replace("'", "''");
            EntraIDAgentPipeBind agent = new EntraIDAgentPipeBind(DisplayName);
            AgentUser existingAgent = agent.GetAgent(GraphRequestHelper);

            if (existingAgent != null)
            {
                throw new PSInvalidOperationException($"An agent user with a similar MailNickname already exists for '{MailNickname}'. Aborting creation.");
            }

            var payload = new Dictionary<string, object>
            {
                { "accountEnabled", AccountEnabled },
                { "displayName", DisplayName },
                { "mailNickname", MailNickname },
                { "userPrincipalName", UserPrincipalName },
                { "identityParentId", IdentityParentId }
            };

            var data = JsonSerializer.Serialize(payload);
            var stringContent = new StringContent(data);
            stringContent.Headers.ContentType = new MediaTypeHeaderValue("application/json");

            try
            {
                AgentUser createdAgent = GraphRequestHelper.Post<AgentUser>("/v1.0/users/microsoft.graph.agentUser", stringContent);

                if (createdAgent == null || string.IsNullOrEmpty(createdAgent.Id))
                {
                    throw new PSInvalidOperationException("Agent creation failed: Microsoft Graph did not return a valid agent object.");
                }

                WriteObject(createdAgent);
            }
            catch (Exception ex)
            {
                throw new PSInvalidOperationException($"Agent creation failed for MailNickname '{MailNickname}'. {ex.Message}");
            }
        }
    }
}