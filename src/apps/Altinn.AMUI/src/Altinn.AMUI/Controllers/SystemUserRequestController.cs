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
    /// API for the Frontend to fetch a Request then reject or approve it.
    /// The adminstration ( CRUD API ) of Requests are done by Vendors directly towards the Authentication component.
    /// </summary>
    [Route("accessmanagement/api/v1/systemuser/request")]
    [ApiController]
    [AutoValidateAntiforgeryTokenIfAuthCookie]
    public class SystemUserRequestController(
        ISystemUserRequestService _systemUserRequestService,
        IOptions<PlatformSettings> _platformSettings,
        IHttpContextAccessor _httpContextAccessor,
        IOptions<GeneralSettings> _generalSettings) : ControllerBase
    {
        /// <summary>
        /// Gets a VendorRequest by Id
        /// </summary>
        /// <returns></returns>
        [Authorize]
        [HttpGet("{requestId}")]
        [ProducesResponseType(typeof(SystemUserRequestFE), StatusCodes.Status200OK)]
        public async Task<ActionResult> GetRequestByRequestId([FromRoute] Guid requestId, CancellationToken cancellationToken)
        {
            var languageCode = LanguageHelper.GetSelectedLanguageCookieValueBackendStandard(_httpContextAccessor.HttpContext);
            Result<SystemUserRequestFE> req = await _systemUserRequestService.GetSystemUserRequest(requestId, languageCode, cancellationToken);
            if (req.IsProblem)
            {
                return req.Problem.ToActionResult();
            }

            return Ok(req.Value);
        }

        /// <summary>
        /// Approve a VendorRequest by Id
        /// </summary>
        /// <returns></returns>
        [Authorize]
        [HttpPost("{partyId}/{requestId}/approve")]
        [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
        public async Task<ActionResult> ApproveSystemUserRequest([FromRoute] int partyId, [FromRoute] Guid requestId, CancellationToken cancellationToken)
        {
            Result<bool> req = await _systemUserRequestService.ApproveSystemUserRequest(partyId, requestId, cancellationToken);
            if (req.IsProblem)
            {
                return req.Problem.ToActionResult();
            }

            return Ok(req.Value);
        }

        /// <summary>
        /// Reject a VendorRequest by Id
        /// </summary>
        /// <returns></returns>
        [Authorize]
        [HttpPost("{partyId}/{requestId}/reject")]
        [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
        public async Task<ActionResult> RejectSystemUserRequest([FromRoute] int partyId, [FromRoute] Guid requestId, CancellationToken cancellationToken)
        {
            Result<bool> req = await _systemUserRequestService.RejectSystemUserRequest(partyId, requestId, cancellationToken);
            if (req.IsProblem)
            {
                return req.Problem.ToActionResult();
            }

            return Ok(req.Value);
        }

        /// <summary>
        /// Escalate VendorRequest by Id
        /// </summary>
        /// <returns></returns>
        [Authorize]
        [HttpPost("{partyId}/{requestId}/escalate")]
        [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
        public async Task<ActionResult> EscalateSystemUserRequest([FromRoute] int partyId, [FromRoute] Guid requestId, CancellationToken cancellationToken)
        {
            Result<bool> req = await _systemUserRequestService.EscalateSystemUserRequest(partyId, requestId, cancellationToken);
            if (req.IsProblem)
            {
                return req.Problem.ToActionResult();
            }

            return Ok(req.Value);
        }

        /// <summary>
        /// Logout
        /// </summary>
        /// <returns></returns>
        [Authorize]
        [HttpGet("{requestId}/logout")]
        public IActionResult Logout(Guid requestId)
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
            HttpContext.Response.Cookies.Append("AltinnLogoutInfo", $"SystemuserRequestId={requestId}", cookieOptions);

            string logoutUrl = $"{_platformSettings.Value.ApiAuthenticationEndpoint}logout";
            return Redirect(logoutUrl);
        }
    }
}