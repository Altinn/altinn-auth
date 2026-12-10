using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Net;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.ClientDelegation;
using Altinn.AMUI.Core.Models.Maskinporten.Frontend;
using Altinn.AMUI.Core.Models.ResourceRegistry;
using Altinn.AMUI.Core.Models.ResourceRegistry.Frontend;
using Altinn.AMUI.Core.Models.SingleRight;
using Altinn.AMUI.Core.Services.Interfaces;
using Altinn.AMUI.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Altinn.AMUI.Controllers
{
    /// <summary>
    /// The <see cref="MaskinportenController"/> provides API endpoints related to Maskinporten administration.
    /// </summary>
    [AutoValidateAntiforgeryTokenIfAuthCookie]
    [Route("accessmanagement/api/v1/maskinporten")]
    public class MaskinportenController : ControllerBase
    {
        private readonly IMaskinportenService _maskinportenService;
        private readonly ILogger _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="MaskinportenController"/> class.
        /// </summary>
        /// <param name="maskinportenService">Maskinporten service.</param>
        /// <param name="logger">Logger.</param>
        public MaskinportenController(
            IMaskinportenService maskinportenService,
            ILogger<MaskinportenController> logger)
        {
            _maskinportenService = maskinportenService;
            _logger = logger;
        }

        /// <summary>
        /// Endpoint for searching Maskinporten scope resources.
        /// </summary>
        /// <param name="parameters">Search parameters.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Paginated Maskinporten scope resources.</returns>
        [HttpGet]
        [Authorize]
        [Route("scopes/search")]
        public async Task<ActionResult<PaginatedList<ServiceResourceFE>>> SearchScopes([FromQuery] PaginatedSearchParams parameters, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext);
                return Ok(await _maskinportenService.SearchScopes(languageCode, parameters, cancellationToken));
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "SearchScopes failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for checking whether a consumer party can delegate a Maskinporten scope resource.
        /// </summary>
        /// <param name="party">The uuid for the consumer party.</param>
        /// <param name="resource">The resource identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The resource delegation check.</returns>
        [HttpGet]
        [Authorize]
        [Route("suppliers/resources/delegationcheck")]
        public async Task<ActionResult<ResourceCheckDto>> ResourceDelegationCheck(
            [Required][FromQuery] Guid party,
            [Required][FromQuery] string resource,
            CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid || string.IsNullOrWhiteSpace(resource))
            {
                return BadRequest(ModelState);
            }

            try
            {
                var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext);
                return Ok(await _maskinportenService.ResourceDelegationCheck(party, resource, languageCode, cancellationToken));
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "ResourceDelegationCheck failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for retrieving Maskinporten scope resources delegated from a consumer party to suppliers.
        /// </summary>
        /// <param name="party">The uuid for the consumer party.</param>
        /// <param name="supplier">Optional supplier organization number.</param>
        /// <param name="resource">Optional resource identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of delegated resources.</returns>
        [HttpGet]
        [Authorize]
        [Route("suppliers/resources")]
        public async Task<ActionResult<List<ResourceDelegation>>> GetSupplierResources(
            [Required][FromQuery] Guid party,
            [FromQuery] string supplier = null,
            [FromQuery] string resource = null,
            CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext);
                return Ok(await _maskinportenService.GetSupplierResources(languageCode, party, supplier, resource, cancellationToken));
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "GetSupplierResources failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for delegating a Maskinporten scope resource from a consumer party to a supplier.
        /// </summary>
        /// <param name="party">The uuid for the consumer party.</param>
        /// <param name="supplier">The supplier organization number.</param>
        /// <param name="resource">The resource identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Whether the resource was delegated.</returns>
        [HttpPost]
        [Authorize]
        [Route("suppliers/resources")]
        public async Task<ActionResult<bool>> AddSupplierResource(
            [Required][FromQuery] Guid party,
            [Required][FromQuery] string supplier,
            [Required][FromQuery] string resource,
            CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid || string.IsNullOrWhiteSpace(supplier) || string.IsNullOrWhiteSpace(resource))
            {
                return BadRequest(ModelState);
            }

            try
            {
                return Ok(await _maskinportenService.AddSupplierResource(party, supplier, resource, cancellationToken));
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AddSupplierResource failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for removing a Maskinporten scope resource delegated from a consumer party to a supplier.
        /// </summary>
        /// <param name="party">The uuid for the consumer party.</param>
        /// <param name="supplier">The supplier organization number.</param>
        /// <param name="resource">The resource identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>No content.</returns>
        /// <response code="204">No Content</response>
        [HttpDelete]
        [Authorize]
        [Route("suppliers/resources")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> RemoveSupplierResource(
            [Required][FromQuery] Guid party,
            [Required][FromQuery] string supplier,
            [Required][FromQuery] string resource,
            CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid || string.IsNullOrWhiteSpace(supplier) || string.IsNullOrWhiteSpace(resource))
            {
                return BadRequest(ModelState);
            }

            try
            {
                await _maskinportenService.RemoveSupplierResource(party, supplier, resource, cancellationToken);
                return NoContent();
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "RemoveSupplierResource failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for retrieving Maskinporten suppliers for a consumer party.
        /// </summary>
        /// <param name="party">The uuid for the consumer party.</param>
        /// <param name="supplier">Optional supplier org number to filter results to a single supplier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of suppliers.</returns>
        [HttpGet]
        [Authorize]
        [Route("suppliers")]
        public async Task<ActionResult<IEnumerable<MaskinportenConnectionFE>>> GetSuppliers([FromQuery] Guid party, [FromQuery] string supplier = null, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                IEnumerable<MaskinportenConnectionFE> suppliers = await _maskinportenService.GetSuppliers(party, supplier, cancellationToken);
                return Ok(suppliers);
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "GetSuppliers failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for adding a Maskinporten supplier for a consumer party.
        /// </summary>
        /// <param name="party">The uuid for the consumer party.</param>
        /// <param name="supplier">The supplier organization number.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The created supplier assignment.</returns>
        [HttpPost]
        [Authorize]
        [Route("suppliers")]
        public async Task<ActionResult<AssignmentDto>> AddSupplier([FromQuery] Guid party, [Required][FromQuery] string supplier, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                AssignmentDto assignment = await _maskinportenService.AddSupplier(party, supplier, cancellationToken);
                return Ok(assignment);
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AddSupplier failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for retrieving Maskinporten consumers for a supplier party.
        /// </summary>
        /// <param name="party">The uuid for the supplier party.</param>
        /// <param name="consumer">Optional consumer org number to filter results to a single consumer.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of consumers.</returns>
        [HttpGet]
        [Authorize]
        [Route("consumers")]
        public async Task<ActionResult<IEnumerable<MaskinportenConnectionFE>>> GetConsumers([FromQuery] Guid party, [FromQuery] string consumer = null, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                IEnumerable<MaskinportenConnectionFE> consumers = await _maskinportenService.GetConsumers(party, consumer, cancellationToken);
                return Ok(consumers);
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "GetConsumers failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for removing a Maskinporten supplier from a consumer party.
        /// </summary>
        /// <param name="party">The uuid for the consumer party.</param>
        /// <param name="supplier">The supplier organization number.</param>
        /// <param name="cascade">Whether to also remove resources delegated to the supplier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="204">No Content</response>
        [HttpDelete]
        [Authorize]
        [Route("suppliers")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<ActionResult> RemoveSupplier([FromQuery] Guid party, [Required][FromQuery] string supplier, [FromQuery] bool cascade = false, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                await _maskinportenService.RemoveSupplier(party, supplier, cascade, cancellationToken);
                return NoContent();
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "RemoveSupplier failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for removing a Maskinporten consumer connection (supplier relinquishes access).
        /// </summary>
        /// <param name="party">The uuid for the party (the supplier).</param>
        /// <param name="consumer">The consumer organization number.</param>
        /// <param name="cascade">Whether to also remove resources received from the consumer.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="204">No Content</response>
        [HttpDelete]
        [Authorize]
        [Route("consumers")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<ActionResult> RemoveConsumer([FromQuery] Guid party, [Required][FromQuery] string consumer, [FromQuery] bool cascade = false, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                await _maskinportenService.RemoveConsumer(party, consumer, cascade, cancellationToken);
                return NoContent();
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "RemoveConsumer failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for retrieving Maskinporten scope resources delegated from consumers to the supplier party.
        /// </summary>
        /// <param name="party">The uuid for the party (the supplier).</param>
        /// <param name="consumer">Optional consumer organization number.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of resources received by the supplier.</returns>
        [HttpGet]
        [Authorize]
        [Route("consumers/resources")]
        public async Task<ActionResult<List<ResourceDelegation>>> GetConsumerResources(
            [Required][FromQuery] Guid party,
            [FromQuery] string consumer = null,
            CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext);
                return Ok(await _maskinportenService.GetConsumerResources(languageCode, party, consumer, cancellationToken));
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "GetConsumerResources failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }

        /// <summary>
        /// Endpoint for removing a Maskinporten scope resource received by the supplier from a consumer.
        /// </summary>
        /// <param name="party">The uuid for the party (the supplier).</param>
        /// <param name="consumer">The consumer organization number.</param>
        /// <param name="resource">The resource identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="204">No Content</response>
        [HttpDelete]
        [Authorize]
        [Route("consumers/resources")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> RemoveConsumerResource(
            [Required][FromQuery] Guid party,
            [Required][FromQuery] string consumer,
            [Required][FromQuery] string resource,
            CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid || string.IsNullOrWhiteSpace(consumer) || string.IsNullOrWhiteSpace(resource))
            {
                return BadRequest(ModelState);
            }

            try
            {
                await _maskinportenService.RemoveConsumerResource(party, consumer, resource, cancellationToken);
                return NoContent();
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "RemoveConsumerResource failed unexpectedly");
                return StatusCode((int)HttpStatusCode.InternalServerError);
            }
        }
    }
}
