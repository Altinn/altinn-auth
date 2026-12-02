using Altinn.AccessManagement.Core.Constants;
using Altinn.AccessManagement.UI.Core.Helpers;
using Altinn.AccessManagement.UI.Core.Models;
using Altinn.AccessManagement.UI.Core.Models.AccessManagement;
using Altinn.AccessManagement.UI.Core.Models.Common.Frontend;
using Altinn.AccessManagement.UI.Core.Models.Profile;
using Altinn.AccessManagement.UI.Core.Models.User;
using Altinn.AccessManagement.UI.Core.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Altinn.AccessManagement.UI.Controllers
{
    /// <summary>
    /// The <see cref="UserController"/> provides the API endpoints related to persons.
    /// </summary>
    [Route("accessmanagement/api/v1/user")]
    public class UserController : ControllerBase
    {
        private readonly IUserService _userService;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ILogger _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="UserController"/> class
        /// </summary>
        public UserController(
            IUserService profileService,
            IHttpContextAccessor httpContextAccessor,
            ILogger<UserController> logger)
        {
            _userService = profileService;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
        }

        /// <summary>
        /// Method that returns the user information about the user that is logged in.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        [Authorize]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        [HttpGet("profile")]
        public async Task<ActionResult<UserProfileFE>> GetUser(CancellationToken cancellationToken = default)
        {
            int userId = AuthenticationHelper.GetUserId(_httpContextAccessor.HttpContext);
            if (userId == 0)
            {
                return BadRequest("The userId is not provided in the context.");
            }

            try
            {
                UserProfileFE user = await _userService.GetUserProfile(userId, cancellationToken);

                if (user == null)
                {
                    return NotFound();
                }

                return Ok(user);
            }
            catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                return StatusCode(500, e.Message);
            }
        }

        /// <summary>
        /// Endpoint for updating the current user's preference for showing deleted parties.
        /// </summary>
        /// <param name="shouldShowDeleted">Whether deleted parties should be shown</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns></returns>
        [HttpPut]
        [Authorize]
        [Route("profile/settingspreferences/showdeleted")]
        public async Task<ActionResult<ProfileSettingPreference>> UpdateShouldShowDeletedPreference([FromBody] bool shouldShowDeleted, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                ProfileSettingPreference newsettings = await _userService.SetShowDeletedProfileSetting(shouldShowDeleted, cancellationToken);
                return newsettings;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "UpdateShouldShowDeletedPreference failed to update parameter");
                return StatusCode(500);
            }
        }

        /// <summary>
        /// Endpoint for reportees the authenticated user can act on behalf of.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns></returns>
        [HttpGet]
        [Authorize]
        [Route("actorlist/old")]
        public async Task<ActionResult<List<AuthorizedParty>>> GetReporteeListForUser(CancellationToken cancellationToken = default)
        {
            try
            {
                List<AuthorizedParty> reporteelist = await _userService.GetReporteeListForUser(cancellationToken);

                if (reporteelist != null)
                {
                    return reporteelist;
                }
                else
                {
                    return StatusCode(404);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "GetReportee failed to fetch reportee information");
                return StatusCode(500);
            }
        }

        /// <summary>
        /// Endpoint for getting the favorite actors of the authenticated user.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A list of partyUuids</returns>
        [HttpGet]
        [Authorize]
        [Route("actorlist/favorites")]
        public async Task<ActionResult<List<string>>> GetFavoriteActorUuids(CancellationToken cancellationToken = default)
        {
            try
            {
                List<string> favorites = await _userService.GetFavoriteActorUuids(cancellationToken);

                if (favorites != null)
                {
                    return favorites;
                }
                else
                {
                    return StatusCode(404);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "GetFavoriteActorUuids failed to fetch actorlist information");
                return StatusCode(500);
            }
        }

        /// <summary>
        /// Endpoint for adding a partyUuid to the favorite actors of the authenticated user.
        /// </summary>
        /// <param name="partyUuid">The uuid of the party to add</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns></returns>
        [HttpPut]
        [Authorize]
        [Route("actorlist/favorites/{partyUuid}")]
        public async Task<ActionResult> AddPartyUuidToFavorites(Guid partyUuid, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                await _userService.AddPartyUuidToFavorites(partyUuid, cancellationToken);
                return Ok();
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "AddPartyUuidToFavorites failed to add partyUuid");
                return StatusCode(500);
            }
        }

        /// <summary>
        /// Endpoint for deleting a partyUuid from the favorite actors of the authenticated user.
        /// </summary>
        /// <param name="partyUuid">The uuid of the party to remove</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns></returns>
        [HttpDelete]
        [Authorize]
        [Route("actorlist/favorites/{partyUuid}")]
        public async Task<ActionResult> DeletePartyUuidFromFavorites(Guid partyUuid, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                await _userService.DeletePartyUuidFromFavorites(partyUuid, cancellationToken);
                return Ok();
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "DeletePartyUuidFromFavorites failed to delete partyUuid");
                return StatusCode(500);
            }
        }

        /// <summary>
        /// Endpoint for retrieving party if party exists in the authenticated users reporteelist.
        /// </summary>
        /// <param name="partyUuid">The partyUuid for the reportee to look up.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Reportee if party is in authenticated users reporteelist.</returns>
        [HttpGet]
        [Authorize]
        [Route("reportee/{partyUuid}")]
        public async Task<ActionResult<AuthorizedPartyFE>> GetPartyFromReporteeListIfExists(Guid partyUuid, CancellationToken cancellationToken = default)
        {
            try
            {
                AuthorizedPartyFE party = await _userService.GetPartyFromReporteeListIfExists(partyUuid, cancellationToken);

                if (party != null)
                {
                    return party;
                }
                else
                {
                    return StatusCode(404);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "GetReportee failed to fetch reportee information");
                return StatusCode(500);
            }
        }

        /// <summary>
        /// Endpoint for checking if the authenticated user has access to a resource.
        /// </summary>
        [HttpGet]
        [Authorize(Policy = AuthzConstants.POLICY_ACCESS_MANAGEMENT_ENDUSER_READ_WITH_PASS_THROUGH)]
        [Route("isAdmin")]
        public ActionResult<bool> IsAdmin()
        {
            if (_httpContextAccessor.HttpContext.Items.TryGetValue("HasRequestedPermission", out object hasPermissionObj) &&
                hasPermissionObj is bool hasPermission)
            {
                return Ok(hasPermission);
            }

            return Ok(false);
        }

        /// <summary>
        /// Endpoint for checking if the authenticated user has access to client admin resource.
        /// </summary>
        [HttpGet]
        [Authorize(Policy = AuthzConstants.POLICY_ACCESS_MANAGEMENT_CLIENT_ADMINISTRATION_READ_WITH_PASS_THROUGH)]
        [Route("isClientAdmin")]
        public ActionResult<bool> IsClientAdmin()
        {
            if (_httpContextAccessor.HttpContext.Items.TryGetValue("HasRequestedPermission", out object hasPermissionObj) &&
                hasPermissionObj is bool hasPermission)
            {
                return Ok(hasPermission);
            }

            return Ok(false);
        }

        /// <summary>
        /// Endpoint for checking if the authenticated user has access to the altinn profil api varslingsdaresser for virksomheter resource.
        /// </summary>
        [HttpGet]
        [Authorize(Policy = AuthzConstants.POLICY_ACCESS_MANAGEMENT_PROFIL_API_VARSLINGSDARESSER_FOR_VIRKSOMHETER_READ_WITH_PASS_THROUGH)]
        [Route("isCompanyProfileAdmin")]
        public ActionResult<bool> IsCompanyProfileAdmin()
        {
            if (_httpContextAccessor.HttpContext.Items.TryGetValue("HasRequestedPermission", out object hasPermissionObj) &&
                hasPermissionObj is bool hasPermission)
            {
                return Ok(hasPermission);
            }

            return Ok(false);
        }

        /// <summary>
        /// Endpoint for checking if the authenticated user has access to the altinn_access_management_hovedadmin resource.
        /// </summary>
        [HttpGet]
        [Authorize(Policy = AuthzConstants.POLICY_ACCESS_MANAGEMENT_HOVEDADMIN_READ_WITH_PASS_THROUGH)]
        [Route("isHovedadmin")]
        public ActionResult<bool> IsHovedadmin()
        {
            if (_httpContextAccessor.HttpContext.Items.TryGetValue("HasRequestedPermission", out object hasPermissionObj) &&
                hasPermissionObj is bool hasPermission)
            {
                return Ok(hasPermission);
            }

            return Ok(false);
        }

        /// <summary>
        /// Endpoint for checking if the authenticated user has access to the altinn_instance_delegation resource.
        /// </summary>
        [HttpGet]
        [Authorize(Policy = AuthzConstants.POLICY_ACCESS_MANAGEMENT_INSTANCE_DELEGATION_READ_WITH_PASS_THROUGH)]
        [Route("isInstanceAdmin")]
        public ActionResult<bool> IsInstanceAdmin()
        {
            if (_httpContextAccessor.HttpContext.Items.TryGetValue("HasRequestedPermission", out object hasPermissionObj) &&
                hasPermissionObj is bool hasPermission)
            {
                return Ok(hasPermission);
            }

            return Ok(false);
        }

        /// <summary>
        /// Endpoint for checking if the authenticated user has access to the altinn_maskinporten_scope_delegation resource.
        /// </summary>
        [HttpGet]
        [Authorize(Policy = AuthzConstants.POLICY_ACCESS_MANAGEMENT_MASKINPORTEN_SCOPE_DELEGATION_READ_WITH_PASS_THROUGH)]
        [Route("isMaskinportenAdmin")]
        public ActionResult<bool> IsMaskinportenAdmin()
        {
            if (_httpContextAccessor.HttpContext.Items.TryGetValue("HasRequestedPermission", out object hasPermissionObj) &&
                hasPermissionObj is bool hasPermission)
            {
                return Ok(hasPermission);
            }

            return Ok(false);
        }
    }
}
