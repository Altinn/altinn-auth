using Altinn.AMUI.Core.Configuration;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.SystemUser.Frontend;
using Altinn.AMUI.Core.Services.Interfaces;
using Altinn.AMUI.Filters;
using Altinn.AMUI.Integration.Configuration;
using Altinn.Authorization.ProblemDetails;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Altinn.AMUI.Controllers
{
    /// <summary>
    /// API for the Frontend to fetch a change request then reject or approve it.
    /// The adminstration ( CRUD API ) of change requests are done by Vendors directly towards the Authentication component.
    /// </summary>
    [Route("accessmanagement/api/v1/systemuser/changerequest")]
    [ApiController]
    [AutoValidateAntiforgeryTokenIfAuthCookie]
    public class SystemUserChangeRequestController(
        ISystemUserChangeRequestService _systemUserChangeRequestService,
        IOptions<PlatformSettings> _platformSettings,
        IHttpContextAccessor _httpContextAccessor,
        IOptions<GeneralSettings> _generalSettings) : ControllerBase
    {
        /// <summary>
        /// Gets a SystemUserChangeRequestFE by Id
        /// </summary>
        /// <returns></returns>
        [Authorize]
        [HttpGet("{changeRequestId}")]
        [ProducesResponseType(typeof(SystemUserChangeRequestFE), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetChangeRequestByRequestId([FromRoute] Guid changeRequestId, CancellationToken cancellationToken)
        {
            var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(_httpContextAccessor.HttpContext);
            Result<SystemUserChangeRequestFE> req = await _systemUserChangeRequestService.GetSystemUserChangeRequest(changeRequestId, languageCode, cancellationToken);
            if (req.IsProblem)
            {
                return req.Problem.ToActionResult();
            }

            return Ok(req.Value);
        }

        /// <summary>
        /// Approve a SystemUserChangeRequestFE by Id
        /// </summary>
        /// <returns></returns>
        [Authorize]
        [HttpPost("{partyId}/{changeRequestId}/approve")]
        [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
        public async Task<ActionResult> ApproveSystemUserChangeRequest([FromRoute] int partyId, [FromRoute] Guid changeRequestId, CancellationToken cancellationToken)
        {
            Result<bool> req = await _systemUserChangeRequestService.ApproveSystemUserChangeRequest(partyId, changeRequestId, cancellationToken);
            if (req.IsProblem)
            {
                return req.Problem.ToActionResult();
            }

            return Ok(req.Value);
        }

        /// <summary>
        /// Reject a SystemUserChangeRequestFE by Id
        /// </summary>
        /// <returns></returns>
        [Authorize]
        [HttpPost("{partyId}/{changeRequestId}/reject")]
        [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
        public async Task<ActionResult> RejectSystemUserChangeRequest([FromRoute] int partyId, [FromRoute] Guid changeRequestId, CancellationToken cancellationToken)
        {
            Result<bool> req = await _systemUserChangeRequestService.RejectSystemUserChangeRequest(partyId, changeRequestId, cancellationToken);
            if (req.IsProblem)
            {
                return req.Problem.ToActionResult();
            }

            return Ok(req.Value);
        }

        /// <summary>
        /// Logout and store change request id in cookie
        /// </summary>
        /// <returns></returns>
        [Authorize]
        [HttpGet("{changeRequestId}/logout")]
        public IActionResult Logout(Guid changeRequestId)
        {
            CookieOptions cookieOptions = new()
            {
                Domain = _generalSettings.Value.Hostname,
                HttpOnly = true,
                Secure = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax
            };

            // store cookie value for redirect
            HttpContext.Response.Cookies.Append("AltinnLogoutInfo", $"SystemuserChangeRequestId={changeRequestId}", cookieOptions);

            string logoutUrl = $"{_platformSettings.Value.ApiAuthenticationEndpoint}logout";
            return Redirect(logoutUrl);
        }
    }
}