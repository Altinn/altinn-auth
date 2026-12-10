using System.ComponentModel.DataAnnotations;
using System.Net;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.Connections;
using Altinn.AMUI.Core.Models.User;
using Altinn.AMUI.Core.Models.User.Frontend;
using Altinn.AMUI.Core.Services.Interfaces;
using Altinn.AMUI.Filters;
using Altinn.AMUI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Altinn.AMUI.Controllers
{
    /// <summary>
    /// The <see cref="ConnectionController"/> provides the API endpoints related to persons.
    /// </summary>
    [Route("accessmanagement/api/v1/connection")]
    [ApiController]
    [AutoValidateAntiforgeryTokenIfAuthCookie]
    public class ConnectionController : ControllerBase
    {
        private readonly IConnectionService _connectionService;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ILogger _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="ConnectionController"/> class
        /// </summary>
        public ConnectionController(
            IConnectionService connectionService,
            IHttpContextAccessor httpContextAccessor,
            ILogger<ConnectionController> logger)
        {
            _connectionService = connectionService;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
        }

        /// <summary>
        ///     Endpoint for revoking all rights associated with a right holder by revoking their status as a right holder for another party.
        /// </summary>
        /// <param name="party">The uuid identifying the party the authenticated user is acting on behalf of.</param>
        /// <param name="from">The uuid identifying the party the authenticated user is acting for.</param>
        /// <param name="to">The uuid identifying the target party to which the assignment should be deleted.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="204">No Content</response>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpDelete]
        [Authorize]
        [Route("reportee")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<ActionResult> RevokeRightHolder([FromQuery] Guid party, [FromQuery] Guid from, [FromQuery] Guid to, CancellationToken cancellationToken = default)
        {
            try
            {
                await _connectionService.RevokeRightHolderConnection(party, from, to, cancellationToken);
                return NoContent();
            }
            catch (HttpStatusException ex)
            {
                if (ex.StatusCode == HttpStatusCode.NoContent)
                {
                    return NoContent();
                }

                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
        }

        /// <summary>
        ///     Endpoint for deleting a system user from the users page. Deletes the system user itself,
        ///     together with all its rights for the party and all its client delegations.
        /// </summary>
        /// <param name="party">The uuid identifying the party that owns the system user.</param>
        /// <param name="systemUser">The uuid identifying the system user to delete.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="204">No Content</response>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpDelete]
        [Authorize]
        [Route("systemuser")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<ActionResult> DeleteSystemUser([FromQuery] Guid party, [FromQuery] Guid systemUser, CancellationToken cancellationToken = default)
        {
            try
            {
                await _connectionService.DeleteSystemUser(party, systemUser, cancellationToken);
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

        /// <summary>
        /// Endpoint for validating a new rightholder through a person identifier (ssn or username) and last name combination.
        /// If the ssn and last name does not match, the endpoint will return 404. Usernames cannot be validated and will return 404.
        /// If the endpont is called with unmatching input too many times, the user calling the endpoint will be blocked for an hour and the request will return 429.
        /// If the combination is valid, the endpoint will return the partyUuid of the person.
        /// </summary>
        /// <param name="validationInput">The person identifier and last name of the person to be looked up</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The partyUuid of the person</returns>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpPost]
        [Authorize]
        [Route("reportee/{partyUuid}/rightholder/validateperson")]
        public async Task<ActionResult<Guid>> ValidatePerson([Required][FromBody] ValidatePersonInput validationInput, CancellationToken cancellationToken = default)
        {
            try
            {
                Guid? partyUuid = await _connectionService.ValidatePerson(validationInput.PersonIdentifier, validationInput.LastName, cancellationToken);

                if (partyUuid != null)
                {
                    return partyUuid;
                }
                else
                {
                    return StatusCode(404);
                }
            }
            catch (HttpStatusException ex)
            {
                if (ex.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    return StatusCode(429);
                }
                else
                {
                    return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: ex.Message));
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "ValidatePerson failed unexpectedly");
                return StatusCode(500);
            }
        }

        /// <summary>
        /// Endpoint for adding an existing party (typically an organization) as a right holder to reportee party.
        /// </summary>
        /// <param name="partyUuid">The uuid of the reportee party</param>
        /// <param name="rightholderPartyUuid">The uuid of the party that will become a rightHolder</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The uuid of the added party</returns>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        /// <response code="429">TooManyRequests</response>
        [HttpPost]
        [Authorize]
        [Route("reportee/{partyUuid}/rightholder")]
        public async Task<ActionResult<Guid>> AddReporteeRightHolder([FromRoute] Guid partyUuid, [FromQuery] Guid rightholderPartyUuid, CancellationToken cancellationToken = default)
        {
            if (rightholderPartyUuid == Guid.Empty)
            {
                return BadRequest("rightholderPartyUuid must be provided.");
            }

            return await AddReporteeRightHolder(() => _connectionService.AddReporteeRightHolderConnection(partyUuid, rightholderPartyUuid, cancellationToken), cancellationToken);
        }

        /// <summary>
        /// Endpoint for adding a person, identified by person identifier (ssn or username) and last name, as a right holder to reportee party.
        /// </summary>
        /// <param name="partyUuid">The uuid of the reportee party</param>
        /// <param name="personInput">The person identifier and last name of the person that will become a rightHolder</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The uuid of the added party</returns>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        /// <response code="429">TooManyRequests</response>
        [HttpPost]
        [Authorize]
        [Route("reportee/{partyUuid}/rightholder/person")]
        public async Task<ActionResult<Guid>> AddReporteePersonRightHolder([FromRoute] Guid partyUuid, [Required][FromBody] PersonInput personInput, CancellationToken cancellationToken = default)
        {
            return await AddReporteeRightHolder(() => _connectionService.AddReporteePersonRightHolderConnection(partyUuid, personInput, cancellationToken), cancellationToken);
        }

        private async Task<ActionResult<Guid>> AddReporteeRightHolder(Func<Task<Guid>> addRightHolder, CancellationToken cancellationToken)
        {
            try
            {
                Guid rightHolderUuid = await addRightHolder();
                return Ok(rightHolderUuid);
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
                else
                {
                    return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: ex.Message));
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AddReporteeRightHolder failed unexpectedly");
                return StatusCode(500);
            }
        }

        /// <summary>
        /// Gets the assignments between the authenticated user's selected party and the specified target party (to, from or both).
        /// </summary>
        /// <param name="party">The string representation of the GUID identifying the party the authenticated user is acting on behalf of.</param>
        /// <param name="from">The string representation of the GUID identifying the party the authenticated user is acting for (optional).</param>
        /// <param name="to">The string representation of the GUID identifying the target party to which the assignment should be created (optional).</param>
        /// <param name="includeClientDelegations">Whether to include client delegations in the response.</param>
        /// <param name="includeAgentConnections">Whether to include agent connections in the response.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <remarks>
        /// Party must match From or To
        /// Either from or to must be provided
        /// </remarks>
        /// <returns>Returns a list of assignments between the authenticated user's selected party and the specified target party.</returns>
        [HttpGet]
        [Authorize]
        [Route("rightholders")]
        public async Task<ActionResult<List<ConnectionFE>>> GetRightholders(
            [FromQuery] Guid party,
            [FromQuery] Guid? from,
            [FromQuery] Guid? to,
            [FromQuery] bool includeClientDelegations = true,
            [FromQuery] bool includeAgentConnections = true,
            CancellationToken cancellationToken = default)
        {
            if (!from.HasValue && !to.HasValue)
            {
                return BadRequest("Either 'from' or 'to' query parameter must be provided.");
            }

            try
            {
                string userPartyID = AuthenticationHelper.GetUserPartyId(_httpContextAccessor.HttpContext);

                var rightHolders = await _connectionService.GetConnections(
                    party,
                    from,
                    to,
                    includeClientDelegations,
                    includeAgentConnections,
                    cancellationToken);

                return Ok(rightHolders);
            }
            catch (HttpStatusException ex)
            {
                _logger.LogError(ex, "Failed fetching rightholders for {PartyUuid}", party);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response"));
            }
        }

        /// <summary>
        /// Gets simplified connections for a party.
        /// Limited endpoint for instance admins without full admin access.
        /// Proxies to backend: GET enduser/connections/users
        /// </summary>
        /// <param name="party">The party UUID.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of simplified connections.</returns>
        [HttpGet]
        [Authorize]
        [Route("simplified")]
        public async Task<ActionResult<List<SimplifiedConnectionFE>>> GetSimplifiedConnections([FromQuery] Guid party, CancellationToken cancellationToken = default)
        {
            if (party == Guid.Empty)
            {
                return BadRequest("Query parameter 'party' must be a non-empty GUID.");
            }

            try
            {
                var connections = await _connectionService.GetSimplifiedConnections(party, cancellationToken);
                return Ok(connections);
            }
            catch (HttpStatusException ex)
            {
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: ex.Message));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "GetSimplifiedConnections failed unexpectedly");
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }
    }
}
