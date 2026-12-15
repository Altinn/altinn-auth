using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.AccessPackage;
using Altinn.AMUI.Core.Models.AccessPackage.Frontend;
using Altinn.AMUI.Core.Services.Interfaces;
using Altinn.AMUI.Filters;
using Altinn.Authorization.ProblemDetails;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Altinn.AMUI.Controllers
{
    /// <summary>
    /// The <see cref="AccessPackageController"/> provides the API endpoints related to access packages.
    /// </summary>
    [Route("accessmanagement/api/v1/accesspackage")]
    [AutoValidateAntiforgeryTokenIfAuthCookie]
    public class AccessPackageController : Controller
    {
        private readonly IAccessPackageService _accessPackageService;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly JsonSerializerOptions _serializerOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        /// <summary>
        /// Initializes a new instance of the <see cref="AccessPackageController"/> class
        /// </summary>
        public AccessPackageController(IAccessPackageService accessPackageService, IHttpContextAccessor httpContextAccessor)
        {
            _accessPackageService = accessPackageService;
            _httpContextAccessor = httpContextAccessor;
            _serializerOptions.Converters.Add(new JsonStringEnumConverter());
        }

        /// <summary>
        ///     Search through all access packages and return matches
        /// </summary>
        /// <param name="searchString">SearchString (mapped to term).</param>
        /// <param name="typeName">Package type name (e.g. organisasjon, person).</param>
        /// <param name="resourceProviderCode">Service owner org codes. Only packages with resources from these service owners are returned.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>All search results, sorted into areas</returns>
        /// <response code="200">OK</response>
        /// <response code="204">No Content</response>
        [HttpGet]
        [Authorize]
        [Route("search")]
        [ProducesResponseType(typeof(List<AccessAreaFE>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<ActionResult<List<AccessAreaFE>>> Search([FromQuery] string searchString, [FromQuery] string typeName = null, [FromQuery] List<string> resourceProviderCode = null, CancellationToken cancellationToken = default)
        {
            var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(_httpContextAccessor.HttpContext);
            try
            {
                return await _accessPackageService.GetSearch(languageCode, searchString, typeName, resourceProviderCode, cancellationToken);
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
        ///     Get all access package accesses granted to or from someone (one or more of the two must be specified)
        /// </summary>
        /// <param name="party">The uuid of the party that is asking for the accesses</param>
        /// <param name="from">The uuid of the party the accesses have been granted from</param>
        /// <param name="to">The uuid of the party the accesses have been granted to</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A dictionary of lists (sorted by access area-id) containing all access package delegations that the right holder has on behalf of the specified right owner</returns>
        /// <response code="200">OK</response>
        /// <response code="204">No Content</response>
        [HttpGet]
        [Authorize]
        [Route("delegations/")]
        [ProducesResponseType(typeof(Dictionary<Guid, List<PackagePermissionFE>>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<ActionResult<Dictionary<Guid, List<PackagePermissionFE>>>> GetDelegations([FromQuery] Guid party, [FromQuery] Guid? from, [FromQuery] Guid? to, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            if (!from.HasValue && !to.HasValue)
            {
                return BadRequest("Either 'from' or 'to' query parameter must be provided.");
            }

            var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(_httpContextAccessor.HttpContext);
            try
            {
                return await _accessPackageService.GetDelegations(party, to, from, languageCode, cancellationToken);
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
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, 500, "Unexpected exception occurred during fetching of access package delegations"));
            }
        }

        /// <summary>
        ///     Get a single access package and its permissions
        /// </summary>
        /// <param name="party">The uuid of the party that is asking for the accesses</param>
        /// <param name="from">The uuid of the party the accesses have been granted from</param>
        /// <param name="to">The uuid of the party the accesses have been granted to</param>
        /// <param name="packageId">The id of the access package</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The package and its permissions</returns>
        [HttpGet]
        [Authorize]
        [Route("permission/{packageId}")]
        public async Task<ActionResult<AccessPackageFE>> GetSinglePackagePermission([FromQuery] Guid party, [FromQuery] Guid? from, [FromQuery] Guid? to, [FromRoute] Guid packageId, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            if (!from.HasValue && !to.HasValue)
            {
                return BadRequest("Either 'from' or 'to' query parameter must be provided.");
            }

            var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(_httpContextAccessor.HttpContext);
            try
            {
                var result = await _accessPackageService.GetSinglePackagePermission(party, to, from, packageId, languageCode, cancellationToken);
                if (result == null)
                {
                    return NotFound();
                }

                return Ok(result);
            }
            catch (HttpStatusException ex)
            {
                if (ex.StatusCode == HttpStatusCode.NotFound)
                {
                    return NotFound();
                }

                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
        }

        /// <summary>
        ///     Endpoint for delegating a accesspackage from the reportee party to a third party
        /// </summary>
        /// <param name="party">The uuid of the party that is performing the access delegation</param>
        /// <param name="to">The id of the right holder that will receive the access</param>
        /// <param name="from">The id of the party that the rightholder will be granted access on behalf of</param>
        /// <param name="packageId">The id of the package to be delegated</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpPost]
        [Authorize]
        [Route("delegations")]
        [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
        public async Task<ActionResult> CreateAccessPackageDelegation([FromQuery] Guid party, [FromQuery] Guid to, [FromQuery] Guid from, [FromQuery] string packageId, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                HttpResponseMessage response = await _accessPackageService.CreateDelegation(party, to, from, packageId, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return Ok(await response.Content.ReadAsStringAsync(cancellationToken));
                }

                var content = await response.Content.ReadFromJsonAsync<AltinnProblemDetails>(cancellationToken);

                if (content?.Extensions is { } extensions &&
                    extensions.TryGetValue("validationErrors", out var validationErrorsObj) &&
                    validationErrorsObj is JsonElement { ValueKind: JsonValueKind.Array } validationErrors)
                {
                    var errorCode = validationErrors.EnumerateArray()
                        .Select(error => error.TryGetProperty("code", out var codeElement) ? codeElement.GetString() : null)
                        .FirstOrDefault(code => code != null);

                    if (errorCode != null)
                    {
                        var problem = ProblemMapper.MapToAmUiError(errorCode);
                        if (problem != null)
                        {
                            return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)response.StatusCode, $"Validation error ({problem.Detail})", detail: errorCode));
                        }
                    }
                }

                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)response.StatusCode, "Unexpected exception occurred during access package delegation"));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, 500, "Unexpected exception occurred during access package delegation"));
            }
        }

        // For later use in display of all packages delegated on behalf of party
        /*
        /// <summary>
        ///     Get all access packages delegated from a single party
        /// </summary>
        /// <returns>List of access package with delegation recipients</returns>
        [HttpGet]
        [Authorize]
        [Route("delegations/{from}")]
        public async Task<ActionResult<List<AccessPackageRecipients>>> GetDelegationsFromParty([FromRoute] Guid from)
        */

        /// <summary>
        ///     Endpoint for revoking access to an access package that has been granted from one party to another.
        /// </summary>
        /// <param name="from">The right owner on which behalf access to the resource has been granted. Provided on urn format</param>
        /// <param name="to">The right holder that has been granted access to the resource. Provided on urn format</param>
        /// <param name="party">The party that is performing the action (must be equal to either to or from)</param>
        /// <param name="packageId">The identifier of the access package that is to be revoked</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="204">No Content</response>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpDelete]
        [Authorize]
        [Route("delegations")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<ActionResult> RevokeAccessPackageAccess([FromQuery] Guid from, [FromQuery] Guid to, [FromQuery] Guid party, [FromQuery] string packageId, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid || (party != to && party != from))
            {
                return BadRequest(ModelState);
            }

            if (string.IsNullOrEmpty(packageId))
            {
                return BadRequest("PackageId is required");
            }

            try
            {
                // Never return the downstream response: serialized, it includes the user's token.
                await _accessPackageService.RevokeAccessPackage(from, to, party, packageId, cancellationToken);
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
        ///     Check if packages can be delegated on behalf of a party
        /// </summary>
        /// <param name="party">The uuid of the party to check delegation on behalf of</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Delegation capability for all packages</returns>
        [HttpGet]
        [Authorize]
        [Route("delegationcheck")]
        public async Task<ActionResult<List<DelegationCheck>>> DelegationCheck([FromQuery] Guid party, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                return await _accessPackageService.DelegationCheck(party, cancellationToken);
            }
            catch (HttpStatusException ex)
            {
                string responseContent = ex.Message;
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: responseContent));
            }
        }
    }
}
