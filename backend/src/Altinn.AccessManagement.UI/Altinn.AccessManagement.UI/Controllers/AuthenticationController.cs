using Altinn.AccessManagement.UI.Core.ClientInterfaces;
using Altinn.AccessManagement.UI.Core.Configuration;
using Altinn.AccessManagement.UI.Filters;
using Altinn.AccessManagement.UI.Integration.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Altinn.AccessManagement.UI.Controllers
{
    /// <summary>
    /// Exposes API endpoints related to authentication.
    /// </summary>
    [ApiController]
    [AutoValidateAntiforgeryTokenIfAuthCookie]
    public class AuthenticationController : ControllerBase
    {
        private readonly IAuthenticationClient _authenticationClient;
        private readonly PlatformSettings _platformSettings;
        private readonly GeneralSettings _generalSettings;
        private readonly ILogger _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="AuthenticationController"/> class
        /// </summary>
        public AuthenticationController(
            IAuthenticationClient authenticationClient,
            IOptions<GeneralSettings> settings,
            IOptions<PlatformSettings> platformSettings,
            IOptions<GeneralSettings> generalSettings,
            ILogger<AuthenticationController> logger)
        {
            _logger = logger;
            _authenticationClient = authenticationClient;
            _platformSettings = platformSettings.Value;
            _generalSettings = generalSettings.Value;
        }

        /// <summary>
        /// Refreshes the AltinnStudioRuntime JwtToken when not in AltinnStudio mode.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Ok result with updated token.</returns>
        [Authorize]
        [HttpGet("accessmanagement/api/v1/authentication/refresh")]
        public async Task<IActionResult> Refresh(CancellationToken cancellationToken = default)
        {
            try
            {
                string token = await _authenticationClient.RefreshToken(cancellationToken);
                CookieOptions runtimeCookieSetting = new CookieOptions
                {
                    Domain = _generalSettings.Hostname,
                    HttpOnly = true,
                    Secure = true,
                    IsEssential = true,
                    SameSite = SameSiteMode.Lax
                };

                if (!string.IsNullOrWhiteSpace(token))
                {
                    HttpContext.Response.Cookies.Append(_platformSettings.JwtCookieName, token, runtimeCookieSetting);
                    return Ok();
                }

                return BadRequest();
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Refresh failed to return updated token");
                return StatusCode(500);
            }
        }
    }
}
