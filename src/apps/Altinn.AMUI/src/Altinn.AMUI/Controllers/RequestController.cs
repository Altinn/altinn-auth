using System.Text.Json;
using System.Text.Json.Serialization;
using Altinn.AMUI.Core.Enums;
using Altinn.AMUI.Core.Exceptions;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.Request.Frontend;
using Altinn.AMUI.Core.Services.Interfaces;
using Altinn.AMUI.Filters;
using Altinn.Authorization.ProblemDetails;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Altinn.AMUI.Controllers
{
    /// <summary>
    ///     Controller responsible for all operations regarding requests
    /// </summary>
    [ApiController]
    [AutoValidateAntiforgeryTokenIfAuthCookie]
    [Route("accessmanagement/api/v1/request")]
    public class RequestController : ControllerBase
    {
        private readonly ILogger<RequestController> _logger;
        private readonly JsonSerializerOptions _serializerOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        private readonly IRequestService _requestService;

        /// <summary>
        ///     Initializes a new instance of the <see cref="RequestController" /> class
        /// </summary>
        public RequestController(
            IRequestService requestService,
            ILogger<RequestController> logger)
        {
            _requestService = requestService;
            _serializerOptions.Converters.Add(new JsonStringEnumConverter());
            _logger = logger;
        }

        /// <summary>
        ///     Endpoint for getting requests sent by a party
        /// </summary>
        /// <param name="party">The acting party</param>
        /// <param name="to">The party the requests were sent to</param>
        /// <param name="status">Status filter</param>
        /// <param name="type">The type of requests to get. Either "resource" or "package"</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpGet]
        [Authorize]
        [Route("sent")]
        [ProducesResponseType(typeof(IEnumerable<RequestFE>), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetSentRequests([FromQuery] Guid party, [FromQuery] Guid? to, [FromQuery] List<RequestStatus> status, [FromQuery] string type, CancellationToken cancellationToken)
        {
            try
            {
                var returnVal = await _requestService.GetSentRequests(party, to, status, type, cancellationToken);
                return Ok(returnVal);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during GetSentRequests: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for getting enriched resource requests sent by a party
        /// </summary>
        /// <param name="party">The acting party</param>
        /// <param name="to">The party the requests were sent to</param>
        /// <param name="status">Status filter</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="404">Not Found</response>
        /// <response code="500">Internal Server Error</response>
        [HttpGet]
        [Authorize]
        [Route("sent/resource")]
        [ProducesResponseType(typeof(IEnumerable<EnrichedResourceRequest>), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetEnrichedSentResourceRequests([FromQuery] Guid party, [FromQuery] Guid? to, [FromQuery] List<RequestStatus> status, CancellationToken cancellationToken)
        {
            try
            {
                var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext);
                var returnVal = await _requestService.GetEnrichedSentResourceRequests(party, to, status, languageCode, cancellationToken);
                return Ok(returnVal);
            }
            catch (ResourceNotFoundException ex)
            {
                return NotFound(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)StatusCodes.Status404NotFound, "Service Resource not found", detail: ex.Message));
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during GetEnrichedSentResourceRequests: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for getting enriched package requests sent by a party
        /// </summary>
        /// <param name="party">The acting party</param>
        /// <param name="to">The party the requests were sent to</param>
        /// <param name="status">Status filter</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="404">Not Found</response>
        /// <response code="500">Internal Server Error</response>
        [HttpGet]
        [Authorize]
        [Route("sent/package")]
        [ProducesResponseType(typeof(IEnumerable<EnrichedPackageRequest>), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetEnrichedSentPackageRequests([FromQuery] Guid party, [FromQuery] Guid? to, [FromQuery] List<RequestStatus> status, CancellationToken cancellationToken)
        {
            try
            {
                var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext);
                var returnVal = await _requestService.GetEnrichedSentPackageRequests(party, to, status, languageCode, cancellationToken);
                return Ok(returnVal);
            }
            catch (ResourceNotFoundException ex)
            {
                return NotFound(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)StatusCodes.Status404NotFound, "Access package not found", detail: ex.Message));
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during GetEnrichedSentPackageRequests: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for getting requests received by a party
        /// </summary>
        /// <param name="party">The acting party</param>
        /// <param name="from">The party who sent the requests</param>
        /// <param name="status">Status filter</param>
        /// <param name="type">The type of requests to get. Either "resource" or "package"</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpGet]
        [Authorize]
        [Route("received")]
        [ProducesResponseType(typeof(IEnumerable<RequestFE>), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetReceivedRequests([FromQuery] Guid party, [FromQuery] Guid? from, [FromQuery] List<RequestStatus> status, [FromQuery] string type, CancellationToken cancellationToken)
        {
            try
            {
                var returnVal = await _requestService.GetReceivedRequests(party, from, status, type, cancellationToken);
                return Ok(returnVal);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during GetReceivedRequests: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for getting enriched requests received by a party
        /// </summary>
        /// <param name="party">The acting party</param>
        /// <param name="from">The party who sent the requests</param>
        /// <param name="status">Status filter</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="404">Not Found</response>
        /// <response code="500">Internal Server Error</response>
        [HttpGet]
        [Authorize]
        [Route("received/resource")]
        [ProducesResponseType(typeof(IEnumerable<EnrichedResourceRequest>), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetEnrichedReceivedResourceRequests([FromQuery] Guid party, [FromQuery] Guid? from, [FromQuery] List<RequestStatus> status, CancellationToken cancellationToken)
        {
            try
            {
                var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext);
                var returnVal = await _requestService.GetEnrichedReceivedResourceRequests(party, from, status, languageCode, cancellationToken);
                return Ok(returnVal);
            }
            catch (ResourceNotFoundException ex)
            {
                return NotFound(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)StatusCodes.Status404NotFound, "Service Resource not found", detail: ex.Message));
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during GetEnrichedReceivedResourceRequests: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for getting enriched package requests received by a party
        /// </summary>
        /// <param name="party">The acting party</param>
        /// <param name="from">The party who sent the requests</param>
        /// <param name="status">Status filter</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="404">Not Found</response>
        /// <response code="500">Internal Server Error</response>
        [HttpGet]
        [Authorize]
        [Route("received/package")]
        [ProducesResponseType(typeof(IEnumerable<EnrichedPackageRequest>), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetEnrichedReceivedPackageRequests([FromQuery] Guid party, [FromQuery] Guid? from, [FromQuery] List<RequestStatus> status, CancellationToken cancellationToken)
        {
            try
            {
                var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext);
                var returnVal = await _requestService.GetEnrichedReceivedPackageRequests(party, from, status, languageCode, cancellationToken);
                return Ok(returnVal);
            }
            catch (ResourceNotFoundException ex)
            {
                return NotFound(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)StatusCodes.Status404NotFound, "Access package not found", detail: ex.Message));
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during GetEnrichedReceivedPackageRequests: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for getting count of requests sent by a party
        /// </summary>
        /// <param name="party">The acting party</param>
        /// <param name="to">The party the requests were sent to</param>
        /// <param name="status">Status filter</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpGet]
        [Authorize]
        [Route("sent/count")]
        [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetSentRequestsCount([FromQuery] Guid party, [FromQuery] Guid? to, [FromQuery] List<RequestStatus> status, CancellationToken cancellationToken)
        {
            try
            {
                var returnVal = await _requestService.GetSentRequestsCount(party, to, status, cancellationToken);
                return Ok(returnVal);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during GetSentRequestsCount: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for getting count of requests received by a party
        /// </summary>
        /// <param name="party">The acting party</param>
        /// <param name="from">The party who sent the requests</param>
        /// <param name="status">Status filter</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpGet]
        [Authorize]
        [Route("received/count")]
        [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetReceivedRequestsCount([FromQuery] Guid party, [FromQuery] Guid? from, [FromQuery] List<RequestStatus> status, CancellationToken cancellationToken)
        {
            try
            {
                var returnVal = await _requestService.GetReceivedRequestsCount(party, from, status, cancellationToken);
                return Ok(returnVal);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during GetReceivedRequestsCount: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for getting count of requests received by each subunit of a party
        /// </summary>
        /// <param name="party">The acting party</param>
        /// <param name="from">The party who sent the requests</param>
        /// <param name="status">Status filter</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpGet]
        [Authorize]
        [Route("received/count/subunits")]
        [ProducesResponseType(typeof(IEnumerable<ReceivedRequestCountSubunitFE>), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetReceivedRequestsCountForSubunits([FromQuery] Guid party, [FromQuery] Guid? from, [FromQuery] List<RequestStatus> status, CancellationToken cancellationToken)
        {
            try
            {
                var returnVal = await _requestService.GetReceivedRequestsCountForSubunits(party, from, status, cancellationToken);
                return Ok(returnVal);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during GetReceivedRequestsCountForSubunits: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for getting a single request by id
        /// </summary>
        /// <param name="party">The acting party</param>
        /// <param name="id">The request id</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpGet]
        [Authorize]
        [Route("{id}")]
        [ProducesResponseType(typeof(RequestFE), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetRequest([FromQuery] Guid party, [FromRoute] Guid id, CancellationToken cancellationToken)
        {
            try
            {
                var returnVal = await _requestService.GetRequest(party, id, cancellationToken);
                return Ok(returnVal);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during GetRequest: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for getting a single draft request by id
        /// </summary>
        /// <param name="id">The request id</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="404">Not Found</response>
        /// <response code="500">Internal Server Error</response>
        [HttpGet]
        [Authorize]
        [Route("draft/{id}")]
        [ProducesResponseType(typeof(RequestFE), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetDraftRequest([FromRoute] Guid id, CancellationToken cancellationToken)
        {
            try
            {
                var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext);
                var returnVal = await _requestService.GetDraftRequest(id, languageCode, cancellationToken);
                return Ok(returnVal);
            }
            catch (ResourceNotFoundException ex)
            {
                return NotFound(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)StatusCodes.Status404NotFound, "Service resource or access package not found", detail: ex.Message));
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during GetDraftRequest: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for creating a resource request
        /// </summary>
        /// <param name="party">The acting party creating the request</param>
        /// <param name="to">The party the request is directed to</param>
        /// <param name="resource">The resource to request</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpPost]
        [Authorize]
        [Route("resource")]
        [ProducesResponseType(typeof(RequestFE), StatusCodes.Status200OK)]
        public async Task<ActionResult> CreateResourceRequest([FromQuery] Guid party, [FromQuery] Guid to, [FromQuery] string resource, CancellationToken cancellationToken)
        {
            try
            {
                var returnVal = await _requestService.CreateResourceRequest(party, to, resource, cancellationToken);
                return Ok(returnVal);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during CreateResourceRequest: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for getting resource requests sent by a party, with the requested rights
        /// </summary>
        /// <param name="party">The acting party</param>
        /// <param name="to">The party the requests were sent to</param>
        /// <param name="status">Status filter</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpGet]
        [Authorize]
        [Route("v2/sent")]
        [ProducesResponseType(typeof(IEnumerable<RequestFE>), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetSentResourceRequestsV2([FromQuery] Guid party, [FromQuery] Guid? to, [FromQuery] List<RequestStatus> status, CancellationToken cancellationToken)
        {
            try
            {
                var returnVal = await _requestService.GetSentResourceRequestsV2(party, to, status, cancellationToken);
                return Ok(returnVal);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during GetSentResourceRequestsV2: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for getting enriched resource requests received by a party, with the requested and approved rights
        /// </summary>
        /// <param name="party">The acting party</param>
        /// <param name="from">The party who sent the requests</param>
        /// <param name="status">Status filter</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="404">Not Found</response>
        /// <response code="500">Internal Server Error</response>
        [HttpGet]
        [Authorize]
        [Route("v2/received/resource")]
        [ProducesResponseType(typeof(IEnumerable<EnrichedResourceRequest>), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetEnrichedReceivedResourceRequestsV2([FromQuery] Guid party, [FromQuery] Guid? from, [FromQuery] List<RequestStatus> status, CancellationToken cancellationToken)
        {
            try
            {
                var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext);
                var returnVal = await _requestService.GetEnrichedReceivedResourceRequestsV2(party, from, status, languageCode, cancellationToken);
                return Ok(returnVal);
            }
            catch (ResourceNotFoundException ex)
            {
                return NotFound(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)StatusCodes.Status404NotFound, "Service Resource not found", detail: ex.Message));
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during GetEnrichedReceivedResourceRequestsV2: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for creating a resource request for the chosen rights
        /// </summary>
        /// <param name="party">The acting party creating the request</param>
        /// <param name="to">The party the request is directed to</param>
        /// <param name="resource">The resource to request</param>
        /// <param name="rightKeys">The rights to request. Leave out to request the whole resource</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpPost]
        [Authorize]
        [Route("v2/resource")]
        [ProducesResponseType(typeof(RequestFE), StatusCodes.Status200OK)]
        public async Task<ActionResult> CreateResourceRequestV2([FromQuery] Guid party, [FromQuery] Guid to, [FromQuery] string resource, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] List<string> rightKeys, CancellationToken cancellationToken)
        {
            try
            {
                Result<RequestFE> result = await _requestService.CreateResourceRequestV2(party, to, resource, rightKeys, cancellationToken);
                if (result.IsProblem)
                {
                    return result.Problem.ToActionResult();
                }

                return Ok(result.Value);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during CreateResourceRequestV2: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for changing the rights asked for in a pending resource request
        /// </summary>
        /// <param name="party">The acting party that sent the request</param>
        /// <param name="id">The request to change</param>
        /// <param name="rightKeys">The rights to request instead</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpPut]
        [Authorize]
        [Route("v2/sent/resource")]
        [ProducesResponseType(typeof(RequestFE), StatusCodes.Status200OK)]
        public async Task<ActionResult> UpdateResourceRequest([FromQuery] Guid party, [FromQuery] Guid id, [FromBody] List<string> rightKeys, CancellationToken cancellationToken)
        {
            try
            {
                Result<RequestFE> result = await _requestService.UpdateResourceRequest(party, id, rightKeys, cancellationToken);
                if (result.IsProblem)
                {
                    return result.Problem.ToActionResult();
                }

                return Ok(result.Value);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during UpdateResourceRequest: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for creating a package request
        /// </summary>
        /// <param name="party">The acting party creating the request</param>
        /// <param name="to">The party the request is directed to</param>
        /// <param name="package">The package to request</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpPost]
        [Authorize]
        [Route("package")]
        [ProducesResponseType(typeof(RequestFE), StatusCodes.Status200OK)]
        public async Task<ActionResult> CreatePackageRequest([FromQuery] Guid party, [FromQuery] Guid to, [FromQuery] string package, CancellationToken cancellationToken)
        {
            try
            {
                var returnVal = await _requestService.CreatePackageRequest(party, to, package, cancellationToken);
                return Ok(returnVal);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during CreatePackageRequest: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for withdrawing a request
        /// </summary>
        /// <param name="party">The acting party withdrawing the request</param>
        /// <param name="id">The request id to withdraw</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpDelete]
        [Authorize]
        [Route("sent/withdraw")]
        [ProducesResponseType(typeof(RequestFE), StatusCodes.Status200OK)]
        public async Task<ActionResult> WithdrawRequest([FromQuery] Guid party, [FromQuery] Guid id, CancellationToken cancellationToken)
        {
            try
            {
                var returnVal = await _requestService.WithdrawRequest(party, id, cancellationToken);
                return Ok(returnVal);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during WithdrawRequest: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for confirming a draft request (transitions Draft → Pending)
        /// </summary>
        /// <param name="party">The acting party confirming the request</param>
        /// <param name="id">The request id to confirm</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpPut]
        [Authorize]
        [Route("draft/confirm")]
        [ProducesResponseType(typeof(RequestFE), StatusCodes.Status200OK)]
        public async Task<ActionResult> ConfirmRequest([FromQuery] Guid party, [FromQuery] Guid id, CancellationToken cancellationToken)
        {
            try
            {
                var returnVal = await _requestService.ConfirmRequest(party, id, cancellationToken);
                return Ok(returnVal);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during ConfirmRequest: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for rejecting a pending request
        /// </summary>
        /// <param name="party">The acting party rejecting the request</param>
        /// <param name="id">The request id to reject</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpPut]
        [Authorize]
        [Route("received/reject")]
        [ProducesResponseType(typeof(RequestFE), StatusCodes.Status200OK)]
        public async Task<ActionResult> RejectRequest([FromQuery] Guid party, [FromQuery] Guid id, CancellationToken cancellationToken)
        {
            try
            {
                var returnVal = await _requestService.RejectRequest(party, id, cancellationToken);
                return Ok(returnVal);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during RejectRequest: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for approving a pending request
        /// </summary>
        /// <param name="party">The acting party approving the request</param>
        /// <param name="id">The request id to approve</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpPut]
        [Authorize]
        [Route("received/approve")]
        [ProducesResponseType(typeof(RequestFE), StatusCodes.Status200OK)]
        public async Task<ActionResult> ApproveRequest([FromQuery] Guid party, [FromQuery] Guid id, CancellationToken cancellationToken)
        {
            try
            {
                var returnVal = await _requestService.ApproveRequest(party, id, cancellationToken);
                return Ok(returnVal);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during ApproveRequest: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }

        /// <summary>
        ///     Endpoint for approving a pending request, giving the selected rights
        /// </summary>
        /// <param name="party">The acting party approving the request</param>
        /// <param name="id">The request id to approve</param>
        /// <param name="rightKeys">The rights to give, for a resource request. Leave out the body to give what was requested. An empty list is not allowed</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpPut]
        [Authorize]
        [Route("v2/received/approve")]
        [ProducesResponseType(typeof(RequestFE), StatusCodes.Status200OK)]
        public async Task<ActionResult> ApproveRequestV2([FromQuery] Guid party, [FromQuery] Guid id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] List<string> rightKeys, CancellationToken cancellationToken)
        {
            try
            {
                Result<RequestFE> result = await _requestService.ApproveRequestV2(party, id, rightKeys, cancellationToken);
                if (result.IsProblem)
                {
                    return result.Problem.ToActionResult();
                }

                return Ok(result.Value);
            }
            catch (HttpStatusException statusEx)
            {
                string responseContent = statusEx.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)statusEx.StatusCode, "Unexpected HttpStatus response from backend", detail: responseContent));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected exception occurred during ApproveRequestV2: {Message}", ex.Message);
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext));
            }
        }
    }
}
