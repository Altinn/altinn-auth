using System.Net;
using Altinn.AMUI.Core.Enums;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.ResourceRegistry;
using Altinn.AMUI.Core.Models.ResourceRegistry.Frontend;
using Altinn.AMUI.Core.Services.Interfaces;
using Altinn.AMUI.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Altinn.AMUI.Controllers
{
    /// <summary>
    ///     Controller for CRUD-operations related to the ResourceRegister.
    /// </summary>
    [ApiController]
    [AutoValidateAntiforgeryTokenIfAuthCookie]
    [Route("accessmanagement/api/v1/resources")]
    public class ResourceController : ControllerBase
    {
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IResourceService _resourceService;

        /// <summary>
        ///     Initializes a new instance of the <see cref="ResourceController" /> class.
        /// </summary>
        /// <param name="resourceService">The resource administration point</param>
        /// <param name="httpContextAccessor">handler for httpcontext</param>
        public ResourceController(
            IResourceService resourceService,
            IHttpContextAccessor httpContextAccessor)
        {
            _resourceService = resourceService;
            _httpContextAccessor = httpContextAccessor;
        }

        /// <summary>
        ///     Gets list of resource owners that has the resource types provided by <paramref name="relevantResourceTypes"/>
        /// </summary>
        /// <param name="relevantResourceTypes">The resource types to find resource owners for. All resource owners are returned when empty.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of resource owners in string format</returns>
        [HttpGet]
        [Authorize]
        [Route("resourceowners")]
        public async Task<ActionResult<List<ResourceOwnerFE>>> GetResourceOwners([FromQuery] List<ResourceType> relevantResourceTypes, CancellationToken cancellationToken = default)
        {
            var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(_httpContextAccessor.HttpContext);
            if (relevantResourceTypes?.Count > 0)
            {
                return await _resourceService.GetResourceOwners(relevantResourceTypes, languageCode, cancellationToken);
            }
            else
            {
                return await _resourceService.GetAllResourceOwners(languageCode, cancellationToken);
            }
        }

        /// <summary>
        ///     Gets a single resource by id.
        /// </summary>
        /// <param name="resourceId">The resource id.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The resource if found.</returns>
        [HttpGet]
        [Authorize]
        public async Task<ActionResult<ServiceResourceFE>> GetResource([FromQuery] string resourceId, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(resourceId))
            {
                return BadRequest();
            }

            var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(_httpContextAccessor.HttpContext);
            ServiceResourceFE resource = await _resourceService.GetResource(resourceId, languageCode, cancellationToken);

            if (resource == null)
            {
                return NotFound();
            }

            return resource;
        }

        /// <summary>
        ///     Search through all delegable service resources and returns matches
        /// </summary>
        /// <param name="parameters">The search string, filters and page to return</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Paginated search results</returns>
        /// <response code="200">OK</response>
        /// <response code="204">No Content</response>
        [HttpGet]
        [Authorize]
        [Route("search")]
        [ProducesResponseType(typeof(PaginatedList<ServiceResourceFE>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<ActionResult<PaginatedList<ServiceResourceFE>>> PaginatedSearch([FromQuery] PaginatedSearchParams parameters, CancellationToken cancellationToken = default)
        {
            var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(_httpContextAccessor.HttpContext);
            try
            {
                return await _resourceService.GetPaginatedSearchResults(languageCode, parameters, cancellationToken: cancellationToken);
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
    }
}
