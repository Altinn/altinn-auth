using System.Net;
using Altinn.AccessManagement.UI.Core.Helpers;
using Altinn.AccessManagement.UI.Core.Models.Connections;
using Altinn.AccessManagement.UI.Core.Models.User;
using Altinn.AccessManagement.UI.Core.Models.User.Frontend;
using Altinn.AccessManagement.UI.Core.Services.Interfaces;
using Altinn.AccessManagement.UI.Filters;
using Altinn.AccessManagement.UI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Altinn.AccessManagement.UI.Controllers
{
    /// <summary>
    /// The <see cref="ConnectionController"/> provides the API endpoints related to persons.
    /// </summary>
    [Route("accessmanagement/api/v1/connection")]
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
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpDelete]
        [Authorize]
        [Route("reportee")]
        public async Task<ActionResult> RevokeRightHolder([FromQuery] Guid party, [FromQuery] Guid from, [FromQuery] Guid to, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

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
        public async Task<ActionResult<Guid>> ValidatePerson([FromBody] ValidatePersonInput validationInput, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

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
        /// Endpoint for adding a new party as a right holder to reportee party. Note that a body of type PersonInput is expected when no rightholderPartyUuid is provided.
        /// </summary>
        /// <param name="partyUuid">The uuid of the reportee party</param>
        /// <param name="rightholderPartyUuid">The uuid of the party that will become a rightHolder (only provided when rightholder is an org)</param>
        /// <param name="personInput">The person that will become a rightHolder. Only used when <paramref name="rightholderPartyUuid"/> is not provided.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The uuid of the added party</returns>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        /// <response code="429">TooManyRequests</response>
        [HttpPost]
        [Authorize]
        [Route("reportee/{partyUuid}/rightholder")]
        public async Task<ActionResult<Guid>> AddReporteeRightHolder([FromRoute] Guid partyUuid, [FromQuery] Guid? rightholderPartyUuid, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] PersonInput personInput = null, CancellationToken cancellationToken = default)
        {
            // The body is only used when no rightholderPartyUuid is given (they are mutually exclusive)
            if (rightholderPartyUuid.HasValue && rightholderPartyUuid != Guid.Empty)
            {
                personInput = null;
            }

            // Clear model state errors for rightholderPartyUuid if personInput is provided (they are mutually exclusive)
            if (personInput != null && ModelState.ContainsKey("rightholderPartyUuid"))
            {
                ModelState.Remove("rightholderPartyUuid");
            }

            if ((rightholderPartyUuid == null || rightholderPartyUuid == Guid.Empty) && personInput == null)
            {
                return BadRequest("Either rightholderPartyUuid or personInput must be provided.");
            }

            // Check for any remaining model state errors, including those [FromBody] found in personInput
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                var rightHolderUuid = await _connectionService.AddReporteeRightHolderConnection(partyUuid, rightholderPartyUuid, personInput, cancellationToken);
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
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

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
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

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
