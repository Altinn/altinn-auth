using System;
using System.ComponentModel.DataAnnotations;
using Altinn.AMUI.Core.Configuration;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.Profile;
using Altinn.AMUI.Core.Services.Interfaces;
using Altinn.AMUI.Filters;
using Altinn.Authorization.ProblemDetails;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Altinn.AMUI.Controllers
{
    /// <summary>
    /// Controller responsible for all operations for lookup
    /// </summary>
    [ApiController]
    [AutoValidateAntiforgeryTokenIfAuthCookie]
    [Route("accessmanagement/api/v1/settings/")]
    public class SettingsController : ControllerBase
    {
        private readonly ILogger _logger;
        private readonly ISettingsService _settingsService;
        private readonly IUserService _userService;
        private readonly GeneralSettings _generalSettings;

        /// <summary>
        /// Initializes a new instance of the <see cref="SettingsController"/> class.
        /// </summary>
        /// <param name="logger">the logger.</param>
        /// <param name="settingsService">service implementation for settings</param>
        /// <param name="userService">service for user profile operations</param>
        /// <param name="generalSettings">general settings</param>
        public SettingsController(
            ILogger<SettingsController> logger,
            ISettingsService settingsService,
            IUserService userService,
            IOptions<GeneralSettings> generalSettings)
        {
            _logger = logger;
            _settingsService = settingsService;
            _userService = userService;
            _generalSettings = generalSettings.Value;
        }

        /// <summary>
        /// Request payload for updating the selected language cookie.
        /// </summary>
        public class UpdateSelectedLanguageRequest
        {
            /// <summary>
            /// Gets or sets the language code to persist.
            /// </summary>
            public string LanguageCode { get; set; } = string.Empty;
        }

        /// <summary>
        /// Updates the Altinn persistent context cookie with the selected language.
        /// </summary>
        /// <param name="request">The selected language</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        [HttpPost]
        [Authorize]
        [Route("language/selectedLanguage")]
        public async Task<IActionResult> UpdateSelectedLanguage([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] UpdateSelectedLanguageRequest request, CancellationToken cancellationToken = default)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.LanguageCode))
            {
                return BadRequest("Language code is required.");
            }

            string altinnStandardLanguage = LanguageHelper.TryGetAltinn2StandardLanguage(request.LanguageCode);

            if (string.IsNullOrEmpty(altinnStandardLanguage))
            {
                return BadRequest("Unsupported language code.");
            }

            SetCookieHeaderValue cookie = new SetCookieHeaderValue("altinnPersistentContext", altinnStandardLanguage)
            {
                Expires = DateTimeOffset.UtcNow.AddDays(1),
                HttpOnly = true,
                Secure = true,
                Path = "/"
            };

            if (!string.IsNullOrWhiteSpace(_generalSettings?.Hostname))
            {
                cookie.Domain = _generalSettings.Hostname;
            }

            Response.Headers.Append(HeaderNames.SetCookie, cookie.ToString());

            await _userService.SetLanguageProfileSetting(request.LanguageCode, cancellationToken);

            return Ok();
        }

        /// <summary>
        /// Endpoint for retrieving notification addresses for an organization
        /// </summary>
        /// <param name="orgNumber">The organization number of the organization</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="200">OK</response>
        /// <response code="204">No Content</response>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpGet]
        [Authorize]
        [Route("org/{orgNumber}/notificationaddresses")]
        [ProducesResponseType(typeof(List<NotificationAddressResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<ActionResult<List<NotificationAddressResponse>>> GetOrganisationNotificationAddresses([FromRoute] string orgNumber, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            if (string.IsNullOrEmpty(orgNumber) || orgNumber.Length != 9 || !int.TryParse(orgNumber, out _))
            {
                return StatusCode(400, "Org number must be a number with 9 digits");
            }

            try
            {
                List<NotificationAddressResponse> addresses = await _settingsService.GetOrganisationNotificationAddresses(orgNumber, cancellationToken);

                if (addresses == null)
                {
                    return NoContent();
                }
                else
                {
                    return addresses;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "GetOrganisationNotificationAddresses failed to fetch organisation notification addresses");
                return StatusCode(500);
            }
        }

        /// <summary>
        /// Endpoint for posting a new address for an organization
        /// </summary>
        /// <param name="orgNumber">The organization number of the organization</param>
        /// <param name="notificationAddress">The notification address to be created</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpPost]
        [Authorize]
        [Route("org/{orgNumber}/notificationaddresses")]
        public async Task<ActionResult<NotificationAddressResponse>> PostNewOrganisationNotificationAddress([FromRoute] string orgNumber, [Required][FromBody] NotificationAddressModel notificationAddress, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            if (string.IsNullOrEmpty(orgNumber) || orgNumber.Length != 9 || !int.TryParse(orgNumber, out _))
            {
                return StatusCode(400, "Org number must be a number with 9 digits");
            }

            try
            {
                Result<NotificationAddressResponse> result = await _settingsService.PostNewOrganisationNotificationAddress(orgNumber, notificationAddress, cancellationToken);

                return result.IsProblem ? result.Problem.ToActionResult() : result.Value;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "PostNewOrganisationNotificationAddress failed to post new address");
                return StatusCode(500);
            }
        }

        /// <summary>
        /// Endpoint for deleting an address for an organization
        /// </summary>
        /// <param name="orgNumber">The organization number of the organization</param>
        /// <param name="notificationAddressId">The id of the notification address to be deleted</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpDelete]
        [Authorize]
        [Route("org/{orgNumber}/notificationaddresses/{notificationAddressId}")]
        public async Task<ActionResult<NotificationAddressResponse>> DeleteOrganisationNotificationAddress([FromRoute] string orgNumber, [FromRoute] int notificationAddressId, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            if (string.IsNullOrEmpty(orgNumber) || orgNumber.Length != 9 || !int.TryParse(orgNumber, out _))
            {
                return StatusCode(400, "Org number must be a number with 9 digits");
            }

            try
            {
                Result<NotificationAddressResponse> result = await _settingsService.DeleteOrganisationNotificationAddress(orgNumber, notificationAddressId, cancellationToken);

                return result.IsProblem ? result.Problem.ToActionResult() : result.Value;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "DeleteOrganisationNotificationAddress failed to delete address");
                return StatusCode(500);
            }
        }

        /// <summary>
        /// Endpoint for editing an already existing address for an organization
        /// </summary>
        /// <param name="orgNumber">The organization number of the organization</param>
        /// <param name="notificationAddressId">The id of the notification address to be changed</param>
        /// <param name="notificationAddress">The updated notification address</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <response code="400">Bad Request</response>
        /// <response code="500">Internal Server Error</response>
        [HttpPut]
        [Authorize]
        [Route("org/{orgNumber}/notificationaddresses/{notificationAddressId}")]
        public async Task<ActionResult<NotificationAddressResponse>> UpdateOrganisationNotificationAddress([FromRoute] string orgNumber, [FromRoute] int notificationAddressId, [Required][FromBody] NotificationAddressModel notificationAddress, CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            if (string.IsNullOrEmpty(orgNumber) || orgNumber.Length != 9 || !int.TryParse(orgNumber, out _))
            {
                return StatusCode(400, "Org number must be a number with 9 digits");
            }

            try
            {
                Result<NotificationAddressResponse> result = await _settingsService.UpdateOrganisationNotificationAddress(orgNumber, notificationAddressId, notificationAddress, cancellationToken);

                return result.IsProblem ? result.Problem.ToActionResult() : result.Value;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "UpdateOrganisationNotificationAddress failed to delete address");
                return StatusCode(500);
            }
        }
    }
}
