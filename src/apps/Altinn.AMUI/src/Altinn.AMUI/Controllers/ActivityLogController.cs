using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.ActivityLog;
using Altinn.AMUI.Core.Models.Common;
using Altinn.AMUI.Core.Services.Interfaces;
using Altinn.AMUI.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Altinn.AMUI.Controllers
{
    /// <summary>
    /// The <see cref="ActivityLogController"/> provides API endpoints for the activity log. The log is
    /// split into areas (connections, request and maskinporten) that all expose the same routes.
    /// </summary>
    [AutoValidateAntiforgeryTokenIfAuthCookie]
    [Route("accessmanagement/api/v1/activitylog")]
    public class ActivityLogController : ControllerBase
    {
        private readonly IActivityLogService _activityLogService;

        /// <summary>
        /// Initializes a new instance of the <see cref="ActivityLogController"/> class.
        /// </summary>
        /// <param name="activityLogService">Activity log service.</param>
        public ActivityLogController(IActivityLogService activityLogService)
        {
            _activityLogService = activityLogService;
        }

        /// <summary>
        /// Endpoint for getting a page of the area's log entries for a party, newest first.
        /// </summary>
        /// <param name="area">The area: connections, request or maskinporten.</param>
        /// <param name="query">Anchor (party and direction), filters and paging.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The page of entries and a link to the next page when more entries exist.</returns>
        [HttpGet]
        [Authorize]
        [Route("{area}")]
        public async Task<ActionResult<PaginatedResult<ActivityLogDto>>> GetActivityLog(
            [FromRoute] string area,
            [FromQuery] ActivityLogQuery query,
            CancellationToken cancellationToken = default)
        {
            if (!ActivityLogArea.IsValid(area))
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                return Ok(await _activityLogService.GetActivityLog(area, query, cancellationToken));
            }
            catch (HttpStatusException ex)
            {
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: ex.Message));
            }
        }

        /// <summary>
        /// Endpoint for getting the filter fields the area offers, so the tab only builds the filters
        /// that apply to it. Call this before <see cref="GetFilterValues"/>.
        /// </summary>
        /// <param name="area">The area: connections, request or maskinporten.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The field names as the API spells them (e.g. From, To, By, Resource).</returns>
        [HttpGet]
        [Authorize]
        [Route("{area}/filter/fields")]
        public async Task<ActionResult<IEnumerable<string>>> GetFilterFields(
            [FromRoute] string area,
            CancellationToken cancellationToken = default)
        {
            if (!ActivityLogArea.IsValid(area))
            {
                return NotFound();
            }

            try
            {
                return Ok(await _activityLogService.GetFilterFields(area, cancellationToken));
            }
            catch (HttpStatusException ex)
            {
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: ex.Message));
            }
        }

        /// <summary>
        /// Endpoint for getting the values occurring in the party's slice of the area for one filter
        /// field, so filter pickers only offer values that give hits.
        /// </summary>
        /// <param name="area">The area: connections, request or maskinporten.</param>
        /// <param name="field">The filter field, one of those the area offers (e.g. from, to, by, resource).</param>
        /// <param name="query">Anchor, filters, term and paging.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The page of values and a link to the next page when more values exist.</returns>
        [HttpGet]
        [Authorize]
        [Route("{area}/filter/{field}")]
        public async Task<ActionResult<PaginatedResult<ActivityLogFilterValueDto>>> GetFilterValues(
            [FromRoute] string area,
            [FromRoute] string field,
            [FromQuery] ActivityLogFilterValuesQuery query,
            CancellationToken cancellationToken = default)
        {
            if (!ActivityLogArea.IsValid(area))
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                return Ok(await _activityLogService.GetFilterValues(area, field, query, cancellationToken));
            }
            catch (HttpStatusException ex)
            {
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: ex.Message));
            }
        }

        /// <summary>
        /// Endpoint for getting the activity type catalog entries the area accepts, with name and
        /// description in the user's selected language. The entries are what the <c>typeId</c> filter of
        /// <see cref="GetActivityLog"/> takes.
        /// </summary>
        /// <param name="area">The area: connections, request or maskinporten.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The catalog entries.</returns>
        [HttpGet]
        [Authorize]
        [Route("{area}/types")]
        public async Task<ActionResult<IEnumerable<ActivityTypeDto>>> GetActivityTypes(
            [FromRoute] string area,
            CancellationToken cancellationToken = default)
        {
            if (!ActivityLogArea.IsValid(area))
            {
                return NotFound();
            }

            try
            {
                string languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(HttpContext);
                return Ok(await _activityLogService.GetActivityTypes(area, languageCode, cancellationToken));
            }
            catch (HttpStatusException ex)
            {
                return new ObjectResult(ProblemDetailsFactory.CreateProblemDetails(HttpContext, (int?)ex.StatusCode, "Unexpected HttpStatus response", detail: ex.Message));
            }
        }
    }
}
