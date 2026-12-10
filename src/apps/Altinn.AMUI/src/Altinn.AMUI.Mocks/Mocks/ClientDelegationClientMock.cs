using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.IO;
using System.Linq;
using Altinn.AMUI.Core.ClientInterfaces;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.ClientDelegation;
using Altinn.AMUI.Core.Models.Connections;
using Altinn.AMUI.Mocks.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Altinn.AMUI.Mocks.Mocks
{
    /// <summary>
    /// Mock class for the <see cref="IClientDelegationClient"/> interface.
    /// </summary>
    public class ClientDelegationClientMock : IClientDelegationClient
    {
        private readonly string dataFolder;

        /// <summary>
        /// Initializes a new instance of the <see cref="ClientDelegationClientMock"/> class.
        /// </summary>
        public ClientDelegationClientMock(
            HttpClient httpClient,
            ILogger<ClientDelegationClientMock> logger,
            IHttpContextAccessor httpContextAccessor)
        {
            dataFolder = Path.Combine(Path.GetDirectoryName(new Uri(typeof(ClientDelegationClientMock).Assembly.Location).LocalPath), "Data");
        }

        /// <inheritdoc />
        public Task<IEnumerable<MyClientDelegation>> GetMyClients(List<Guid> provider = null, CancellationToken cancellationToken = default)
        {
            if (provider?.Count > 0)
            {
                Util.ThrowExceptionIfTriggerParty(provider[0].ToString());
            }

            string dataPath = Path.Combine(dataFolder, "ClientDelegation", "myClients.json");
            return Task.FromResult<IEnumerable<MyClientDelegation>>(Util.GetMockData<List<MyClientDelegation>>(dataPath));
        }

        /// <inheritdoc />
        public Task RemoveMyClientProvider(Guid provider, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(provider.ToString());
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task RemoveMyClientAccessPackages(Guid provider, Guid from, DelegationBatchInputDto payload, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(provider.ToString());
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task<IEnumerable<ClientDelegation>> GetClients(Guid party, List<string> roles = null, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(party.ToString());

            string dataPath = Path.Combine(dataFolder, "ClientDelegation", "clients.json");
            return Task.FromResult<IEnumerable<ClientDelegation>>(Util.GetMockData<List<ClientDelegation>>(dataPath));
        }

        /// <inheritdoc />
        public Task<IEnumerable<AgentDelegation>> GetAgents(Guid party, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(party.ToString());

            string dataPath = Path.Combine(dataFolder, "ClientDelegation", "agents.json");
            return Task.FromResult<IEnumerable<AgentDelegation>>(Util.GetMockData<List<AgentDelegation>>(dataPath));
        }

        /// <inheritdoc />
        public Task<IEnumerable<ClientDelegation>> GetAgentAccessPackages(Guid party, Guid to, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(party.ToString());

            string dataPath = Path.Combine(dataFolder, "ClientDelegation", "agentsAccessPackages.json");
            return Task.FromResult<IEnumerable<ClientDelegation>>(Util.GetMockData<List<ClientDelegation>>(dataPath));
        }

        /// <inheritdoc />
        public Task<IEnumerable<AgentDelegation>> GetClientAccessPackages(Guid party, Guid from, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(party.ToString());

            string dataPath = Path.Combine(dataFolder, "ClientDelegation", "clientsAccessPackages.json");
            return Task.FromResult<IEnumerable<AgentDelegation>>(Util.GetMockData<List<AgentDelegation>>(dataPath));
        }

        /// <inheritdoc />
        public Task<List<DelegationDto>> AddAgentAccessPackages(Guid party, Guid from, Guid to, DelegationBatchInputDto payload, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(party.ToString());

            string dataPath = Path.Combine(dataFolder, "ClientDelegation", "agentsAccessPackagesDelegations.json");
            return Task.FromResult(Util.GetMockData<List<DelegationDto>>(dataPath));
        }

        /// <inheritdoc />
        public Task RemoveAgentAccessPackages(Guid party, Guid from, Guid to, DelegationBatchInputDto payload, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(party.ToString());
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task<AssignmentDto> AddAgent(Guid party, Guid? to, PersonInput personInput = null, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(party.ToString());

            if (party == Guid.Parse("00000000-0000-0000-0000-000000000429"))
            {
                throw new HttpStatusException("Status Error", "Too many requests", HttpStatusCode.TooManyRequests, null, "Too many requests");
            }

            return Task.FromResult(new AssignmentDto
            {
                Id = Guid.Parse("99999999-9999-9999-9999-999999999999"),
                RoleId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
                FromId = party,
                ToId = to ?? Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            });
        }

        /// <inheritdoc />
        public Task RemoveAgent(Guid party, Guid to, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(party.ToString());
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task DeleteSystemUser(Guid party, Guid systemUser, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(party.ToString());
            return Task.CompletedTask;
        }
        /// <inheritdoc />
        public Task<IEnumerable<ClientDelegation>> GetAgentResources(Guid party, Guid to, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(party.ToString());

            string dataPath = Path.Combine(dataFolder, "ClientDelegation", "agentResources.json");
            return Task.FromResult<IEnumerable<ClientDelegation>>(Util.GetMockData<List<ClientDelegation>>(dataPath));
        }

        /// <inheritdoc />
        public Task<IEnumerable<AgentDelegation>> GetClientResources(Guid party, Guid from, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(party.ToString());

            string dataPath = Path.Combine(dataFolder, "ClientDelegation", "clientResources.json");
            return Task.FromResult<IEnumerable<AgentDelegation>>(Util.GetMockData<List<AgentDelegation>>(dataPath));
        }

        /// <inheritdoc />
        public Task<List<ResourceDelegationDto>> AddAgentResources(Guid party, Guid from, Guid to, ResourceDelegationBatchInputDto payload, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(party.ToString());

            List<ResourceDelegationDto> delegations = payload.Values
                .SelectMany(permission => permission.Resources.Select(_ => new ResourceDelegationDto
                {
                    ResourceId = Guid.NewGuid(),
                    RoleId = Guid.NewGuid(),
                    FromId = from,
                    ToId = to,
                    ViaId = party,
                }))
                .ToList();

            return Task.FromResult(delegations);
        }

        /// <inheritdoc />
        public Task RemoveAgentResources(Guid party, Guid from, Guid to, ResourceDelegationBatchInputDto payload, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(party.ToString());
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task RemoveMyClientResources(Guid provider, Guid from, ResourceDelegationBatchInputDto payload, CancellationToken cancellationToken = default)
        {
            Util.ThrowExceptionIfTriggerParty(provider.ToString());
            return Task.CompletedTask;
        }
    }
}
