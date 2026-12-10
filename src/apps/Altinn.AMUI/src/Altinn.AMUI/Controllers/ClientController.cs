using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Net;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.ClientDelegation;
using Altinn.AMUI.Core.Models.ClientDelegation.Frontend;
using Altinn.AMUI.Core.Models.Common;
using Altinn.AMUI.Core.Models.Connections;
using Altinn.AMUI.Core.Services.Interfaces;
using Altinn.AMUI.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Altinn.AMUI.Controllers
{
    /// <summary>
    /// The <see cref="ClientController"/> provides API endpoints related to client delegations.
    /// </summary>
    [Route("accessmanagement/api/v1/clientdelegations")]
    [ApiController]
    [AutoValidateAntiforgeryTokenIfAuthCookie]
    public class ClientController : ControllerBase
    {
        private const string PayloadRequiredMessage = "Delegation payload is required.";

        private readonly IClientService _clientService;
        private readonly ILogger _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="ClientController"/> class.
        /// </summary>
        public ClientController(
            IClientService clientService,
            ILogger<ClientController> logger)
        {
            _clientService = clientService;
            _logger = logger;
        }

        /// <summary>
        /// Endpoint for retrieving clients delegated to the authenticated user.
        /// </summary>
        /// <param name="provider">Optional provider party uuids.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of providers and delegated clients.</returns>
        [HttpGet]
        [Authorize]
        [Route("my/clients")]
        public async Task<ActionResult<IEnumerable<MyClientDelegationFE>>> GetMyClients(
            [FromQuery] List<Guid> provider = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                IEnumerable<MyClientDelegationFE> clients = await _clientService.GetMyClients(LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext), provider, cancellationToken);
                return Ok(clients);
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetMyClients failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for removing a client-provider relationship for the authenticated user.
        /// </summary>
        /// <param name="provider">The provider party uuid.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>No content on success.</returns>
        /// <response code="204">No Content</response>
        [HttpDelete]
        [Authorize]
        [Route("my/clientproviders")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> RemoveMyClientProvider(
            [FromQuery] Guid provider,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await _clientService.RemoveMyClientProvider(provider, cancellationToken);
                return NoContent();
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "RemoveMyClientProvider failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for removing delegated access packages for the authenticated user from a client via provider.
        /// </summary>
        /// <param name="provider">The provider party uuid.</param>
        /// <param name="from">The client party uuid.</param>
        /// <param name="payload">Delegation payload.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>No content on success.</returns>
        /// <response code="204">No Content</response>
        [HttpDelete]
        [Authorize]
        [Route("my/clients")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> RemoveMyClientAccessPackages(
            [FromQuery] Guid provider,
            [FromQuery] Guid from,
            [Required][FromBody] DelegationBatchInputDto payload,
            CancellationToken cancellationToken = default)
        {
            if (payload == null)
            {
                return BadRequest(PayloadRequiredMessage);
            }

            try
            {
                await _clientService.RemoveMyClientAccessPackages(provider, from, payload, cancellationToken);
                return NoContent();
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "RemoveMyClientAccessPackages failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for retrieving clients for a party.
        /// </summary>
        /// <param name="party">The uuid for the party.</param>
        /// <param name="roles">Optional list of role identifiers to filter by.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of clients.</returns>
        [HttpGet]
        [Authorize]
        [Route("clients")]
        public async Task<ActionResult<IEnumerable<ClientDelegationFE>>> GetClients(
            [FromQuery] Guid party,
            [FromQuery] List<string> roles = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                IEnumerable<ClientDelegationFE> clients = await _clientService.GetClients(party, LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext), roles, cancellationToken);
                return Ok(clients);
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetClients failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for retrieving agents for a party.
        /// </summary>
        /// <param name="party">The uuid for the party.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of agents.</returns>
        [HttpGet]
        [Authorize]
        [Route("agents")]
        public async Task<ActionResult<IEnumerable<AgentDelegationFE>>> GetAgents([FromQuery] Guid party, CancellationToken cancellationToken = default)
        {
            try
            {
                IEnumerable<AgentDelegationFE> agents = await _clientService.GetAgents(party, LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext), cancellationToken);
                return Ok(agents);
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetAgents failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for retrieving access packages delegated to an agent via a party.
        /// </summary>
        /// <param name="party">The uuid for the party.</param>
        /// <param name="to">The uuid for the agent party.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of clients with delegated access packages.</returns>
        [HttpGet]
        [Authorize]
        [Route("agents/accesspackages")]
        public async Task<ActionResult<IEnumerable<ClientDelegationFE>>> GetAgentAccessPackages([FromQuery] Guid party, [FromQuery] Guid to, CancellationToken cancellationToken = default)
        {
            try
            {
                IEnumerable<ClientDelegationFE> clients = await _clientService.GetAgentAccessPackages(party, to, LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext), cancellationToken);
                return Ok(clients);
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetAgentAccessPackages failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for retrieving access packages delegated from a client via a party.
        /// </summary>
        /// <param name="party">The uuid for the party.</param>
        /// <param name="from">The uuid for the client party.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of agents with delegated access packages.</returns>
        [HttpGet]
        [Authorize]
        [Route("clients/accesspackages")]
        public async Task<ActionResult<IEnumerable<AgentDelegationFE>>> GetClientAccessPackages([FromQuery] Guid party, [FromQuery] Guid from, CancellationToken cancellationToken = default)
        {
            try
            {
                IEnumerable<AgentDelegationFE> agents = await _clientService.GetClientAccessPackages(party, from, LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext), cancellationToken);
                return Ok(agents);
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetClientAccessPackages failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for adding access packages for an agent via a party.
        /// </summary>
        /// <param name="party">The uuid for the party.</param>
        /// <param name="from">The uuid for the client party.</param>
        /// <param name="to">The uuid for the agent party.</param>
        /// <param name="payload">Delegation payload.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of delegated access packages.</returns>
        [HttpPost]
        [Authorize]
        [Route("agents/accesspackages")]
        public async Task<ActionResult<IEnumerable<DelegationDto>>> AddAgentAccessPackages(
            [FromQuery] Guid party,
            [FromQuery] Guid from,
            [FromQuery] Guid to,
            [Required][FromBody] DelegationBatchInputDto payload,
            CancellationToken cancellationToken = default)
        {
            if (payload == null)
            {
                return BadRequest(PayloadRequiredMessage);
            }

            try
            {
                List<DelegationDto> delegations = await _clientService.AddAgentAccessPackages(party, from, to, payload, cancellationToken);
                return Ok(delegations);
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AddAgentAccessPackages failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for removing access packages for an agent via a party.
        /// </summary>
        /// <param name="party">The uuid for the party.</param>
        /// <param name="from">The uuid for the client party.</param>
        /// <param name="to">The uuid for the agent party.</param>
        /// <param name="payload">Delegation payload.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>No content on success.</returns>
        /// <response code="204">No Content</response>
        [HttpDelete]
        [Authorize]
        [Route("agents/accesspackages")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> RemoveAgentAccessPackages(
            [FromQuery] Guid party,
            [FromQuery] Guid from,
            [FromQuery] Guid to,
            [Required][FromBody] DelegationBatchInputDto payload,
            CancellationToken cancellationToken = default)
        {
            if (payload == null)
            {
                return BadRequest(PayloadRequiredMessage);
            }

            try
            {
                await _clientService.RemoveAgentAccessPackages(party, from, to, payload, cancellationToken);
                return NoContent();
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "RemoveAgentAccessPackages failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for retrieving the resources delegated to an agent via a party.
        /// Only served by the v2 client delegation API.
        /// </summary>
        /// <param name="party">The uuid for the party.</param>
        /// <param name="to">The uuid for the agent party.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of clients with delegated resources.</returns>
        [HttpGet]
        [Authorize]
        [Route("agents/resources")]
        public async Task<ActionResult<IEnumerable<ClientDelegationFE>>> GetAgentResources([FromQuery] Guid party, [FromQuery] Guid to, CancellationToken cancellationToken = default)
        {
            try
            {
                IEnumerable<ClientDelegationFE> clients = await _clientService.GetAgentResources(party, to, LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext), cancellationToken);
                return Ok(clients);
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetAgentResources failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for retrieving the resources delegated from a client via a party.
        /// Only served by the v2 client delegation API.
        /// </summary>
        /// <param name="party">The uuid for the party.</param>
        /// <param name="from">The uuid for the client party.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of agents with delegated resources.</returns>
        [HttpGet]
        [Authorize]
        [Route("clients/resources")]
        public async Task<ActionResult<IEnumerable<AgentDelegationFE>>> GetClientResources([FromQuery] Guid party, [FromQuery] Guid from, CancellationToken cancellationToken = default)
        {
            try
            {
                IEnumerable<AgentDelegationFE> agents = await _clientService.GetClientResources(party, from, LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext), cancellationToken);
                return Ok(agents);
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetClientResources failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for adding resources for an agent via a party.
        /// Only served by the v2 client delegation API.
        /// </summary>
        /// <param name="party">The uuid for the party.</param>
        /// <param name="from">The uuid for the client party.</param>
        /// <param name="to">The uuid for the agent party.</param>
        /// <param name="payload">Resource delegation payload, holding resource registry ids.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of delegated resources.</returns>
        [HttpPost]
        [Authorize]
        [Route("agents/resources")]
        public async Task<ActionResult<IEnumerable<ResourceDelegationDto>>> AddAgentResources(
            [FromQuery] Guid party,
            [FromQuery] Guid from,
            [FromQuery] Guid to,
            [Required][FromBody] ResourceDelegationBatchInputDto payload,
            CancellationToken cancellationToken = default)
        {
            if (payload == null)
            {
                return BadRequest(PayloadRequiredMessage);
            }

            try
            {
                List<ResourceDelegationDto> delegations = await _clientService.AddAgentResources(party, from, to, payload, cancellationToken);
                return Ok(delegations);
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AddAgentResources failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for removing resources for an agent via a party.
        /// Only served by the v2 client delegation API.
        /// </summary>
        /// <param name="party">The uuid for the party.</param>
        /// <param name="from">The uuid for the client party.</param>
        /// <param name="to">The uuid for the agent party.</param>
        /// <param name="payload">Resource delegation payload, holding resource registry ids.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>No content on success.</returns>
        /// <response code="204">No Content</response>
        [HttpDelete]
        [Authorize]
        [Route("agents/resources")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> RemoveAgentResources(
            [FromQuery] Guid party,
            [FromQuery] Guid from,
            [FromQuery] Guid to,
            [Required][FromBody] ResourceDelegationBatchInputDto payload,
            CancellationToken cancellationToken = default)
        {
            if (payload == null)
            {
                return BadRequest(PayloadRequiredMessage);
            }

            try
            {
                await _clientService.RemoveAgentResources(party, from, to, payload, cancellationToken);
                return NoContent();
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "RemoveAgentResources failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for removing delegated resources for the authenticated user from a client via a provider.
        /// Only served by the v2 client delegation API.
        /// </summary>
        /// <param name="provider">The uuid for the provider party.</param>
        /// <param name="from">The uuid for the client party.</param>
        /// <param name="payload">Resource delegation payload, holding resource registry ids.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>No content on success.</returns>
        /// <response code="204">No Content</response>
        [HttpDelete]
        [Authorize]
        [Route("my/clients/resources")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> RemoveMyClientResources(
            [FromQuery] Guid provider,
            [FromQuery] Guid from,
            [Required][FromBody] ResourceDelegationBatchInputDto payload,
            CancellationToken cancellationToken = default)
        {
            if (payload == null)
            {
                return BadRequest(PayloadRequiredMessage);
            }

            try
            {
                await _clientService.RemoveMyClientResources(provider, from, payload, cancellationToken);
                return NoContent();
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "RemoveMyClientResources failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for adding an existing party (typically an organization) as a new agent for a party.
        /// </summary>
        /// <param name="party">The uuid for the party.</param>
        /// <param name="to">The uuid for the agent party.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Assignment details for the agent.</returns>
        /// <response code="400">Bad Request</response>
        /// <response code="429">TooManyRequests</response>
        /// <response code="500">Internal Server Error</response>
        [HttpPost]
        [Authorize]
        [Route("agents")]
        public async Task<ActionResult<AssignmentDto>> AddAgent([FromQuery] Guid party, [FromQuery] Guid to, CancellationToken cancellationToken = default)
        {
            if (to == Guid.Empty)
            {
                return BadRequest("to must be provided.");
            }

            return await AddAgent(() => _clientService.AddAgent(party, to, cancellationToken));
        }

        /// <summary>
        /// Endpoint for adding a person, identified by person identifier (ssn or username) and last name, as a new agent for a party.
        /// </summary>
        /// <param name="party">The uuid for the party.</param>
        /// <param name="personInput">The person identifier and last name of the person to add as agent.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Assignment details for the agent.</returns>
        /// <response code="400">Bad Request</response>
        /// <response code="429">TooManyRequests</response>
        /// <response code="500">Internal Server Error</response>
        [HttpPost]
        [Authorize]
        [Route("agents/person")]
        public async Task<ActionResult<AssignmentDto>> AddPersonAgent([FromQuery] Guid party, [Required][FromBody] PersonInput personInput, CancellationToken cancellationToken = default)
        {
            return await AddAgent(() => _clientService.AddPersonAgent(party, personInput, cancellationToken));
        }

        private async Task<ActionResult<AssignmentDto>> AddAgent(Func<Task<AssignmentDto>> addAgent)
        {
            try
            {
                AssignmentDto assignment = await addAgent();
                return Ok(assignment);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (HttpStatusException ex)
            {
                if (ex.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    return StatusCode(429);
                }

                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AddAgent failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for removing an agent for a party.
        /// </summary>
        /// <param name="party">The uuid for the party.</param>
        /// <param name="to">The uuid for the agent party.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="204">No Content</response>
        [HttpDelete]
        [Authorize]
        [Route("agents")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> RemoveAgent([FromQuery] Guid party, [FromQuery] Guid to, CancellationToken cancellationToken = default)
        {
            try
            {
                await _clientService.RemoveAgent(party, to, cancellationToken);
                return NoContent();
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "RemoveAgent failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for deleting a system user from client administration. Deletes the system user itself,
        /// together with all its client delegations and all its rights for the party.
        /// </summary>
        /// <param name="party">The uuid for the party that owns the system user.</param>
        /// <param name="systemUser">The uuid for the system user.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="204">No Content</response>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpDelete]
        [Authorize]
        [Route("systemuser")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> DeleteSystemUser([FromQuery] Guid party, [FromQuery] Guid systemUser, CancellationToken cancellationToken = default)
        {
            try
            {
                await _clientService.DeleteSystemUser(party, systemUser, cancellationToken);
                return NoContent();
            }
            catch (HttpStatusException ex)
            {
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: ex.Message));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "DeleteSystemUser failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }
    }
}
