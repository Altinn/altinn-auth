using System.Text.Json;
using System.Web;
using Altinn.AccessManagement.Models;
using Altinn.AccessManagement.UI.Core.Configuration;
using Altinn.AccessManagement.UI.Core.Helpers;
using Altinn.AccessManagement.UI.Core.Services.Interfaces;
using Altinn.AccessManagement.UI.Integration.Configuration;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;

namespace Altinn.AccessManagement.UI.Controllers
{
    /// <summary>
    ///     HomeController
    /// </summary>
    [Route("accessmanagement/")]
    [Route("accessmanagement/ui")]
    [Route("accessmanagement/ui/{*AnyValue}")]
    public class HomeController : Controller
    {
        private readonly IAntiforgery _antiforgery;
        private readonly IWebHostEnvironment _env;
        private readonly GeneralSettings _generalSettings;
        private readonly IFeatureManager _featureManager;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly PlatformSettings _platformSettings;
        private readonly IUserService _userService;
        private readonly ILogger<HomeController> _logger;

        /// <summary>
        ///     Initializes a new instance of the <see cref="HomeController" /> class.
        /// </summary>
        /// <param name="frontEndEntrypoints">Configuration of frontend entry points</param>
        /// <param name="antiforgery">the anti forgery service</param>
        /// <param name="platformSettings">settings related to the platform</param>
        /// <param name="env">the current environment</param>
        /// <param name="httpContextAccessor">http context</param>
        /// <param name="generalSettings">general settings</param>
        /// <param name="featureManager">the feature manager holding the current feature flag values</param>
        /// <param name="userService">user service to look up things about the user</param>
        /// <param name="logger">the logger</param>
        public HomeController(
            IOptions<FrontEndEntryPointOptions> frontEndEntrypoints,
            IAntiforgery antiforgery,
            IOptions<PlatformSettings> platformSettings,
            IWebHostEnvironment env,
            IHttpContextAccessor httpContextAccessor,
            IOptions<GeneralSettings> generalSettings,
            IFeatureManager featureManager,
            IUserService userService,
            ILogger<HomeController> logger)
        {
            _antiforgery = antiforgery;
            _platformSettings = platformSettings.Value;
            _env = env;
            _httpContextAccessor = httpContextAccessor;
            _generalSettings = generalSettings.Value;
            _featureManager = featureManager;
            _userService = userService;
            _logger = logger;
        }

        /// <summary>
        ///     Gets the app frontend view for Accessmanagement
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>View result</returns>
        [HttpGet]
        public async Task<IActionResult> Index(CancellationToken cancellationToken = default)
        {
            // See comments in the configuration of Antiforgery in MvcConfiguration.cs.
            AntiforgeryTokenSet tokens = _antiforgery.GetAndStoreTokens(HttpContext);
            HttpContext.Response.Cookies.Append("XSRF-TOKEN", tokens.RequestToken, new CookieOptions
            {
                Secure = !_env.IsDevelopment(),
                HttpOnly = false, // Make this cookie readable by Javascript.
                SameSite = SameSiteMode.Strict
            });

            if (await ShouldShowAppView(cancellationToken))
            {
                ViewBag.featureFlags = await GetFeatureFlags();
                return View();
            }

            string queryString = Request.QueryString.HasValue ? $"{Request.QueryString.Value}&openAccountMenu=true" : "?openAccountMenu=true";
            string goToUrl = HttpUtility.UrlEncode($"{_generalSettings.FrontendBaseUrl}{Request.Path}{queryString}");
            string redirectUrl = $"{_platformSettings.ApiAuthenticationEndpoint}authentication?goto={goToUrl}";

            return Redirect(redirectUrl);
        }

        private static string ToHtmlLang(string frontendCode) => frontendCode switch
        {
            "no_nn" => "nn",
            "en" => "en",
            _ => "nb"
        };

        /// <summary>
        ///     Gets all feature flags as a dictionary exposed to the frontend as window.featureFlags,
        ///     keyed by the camel cased flag name without its "AccessManagementUI." prefix
        ///     (e.g. "AccessManagementUI.ShowHandledRequests" => "showHandledRequests")
        /// </summary>
        private async Task<Dictionary<string, bool>> GetFeatureFlags()
        {
            Dictionary<string, bool> featureFlags = new Dictionary<string, bool>();
            await foreach (string featureName in _featureManager.GetFeatureNamesAsync())
            {
                string flagName = featureName[(featureName.LastIndexOf('.') + 1)..];
                featureFlags[JsonNamingPolicy.CamelCase.ConvertName(flagName)] = await _featureManager.IsEnabledAsync(featureName);
            }

            return featureFlags;
        }

        private async Task<string> SetLanguageCookie(CancellationToken cancellationToken)
        {
            string languageCode = "no_nb";

            int userId = AuthenticationHelper.GetUserId(HttpContext);
            if (userId > 0)
            {
                try
                {
                    var profile = await _userService.GetUserProfile(userId, cancellationToken);
                    string profileLanguage = profile?.ProfileSettingPreference?.Language;
                    if (!string.IsNullOrEmpty(profileLanguage))
                    {
                        string frontendCode = LanguageHelper.GetFrontendStandardLanguage(profileLanguage);
                        if (!string.IsNullOrEmpty(frontendCode))
                        {
                            languageCode = frontendCode;
                        }
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    _logger.LogWarning(ex, "Failed to read language preference from profile for userId {UserId}. Falling back to default.", userId);
                }
            }

            HttpContext.Response.Cookies.Append("selectedLanguage", languageCode, new CookieOptions
            {
                // Make this cookie readable by Javascript.
                HttpOnly = false,
                Secure = !_env.IsDevelopment(),
                SameSite = SameSiteMode.Lax,
            });

            return languageCode;
        }

        private async Task CheckAndSetPartyRepresentationCookies(CancellationToken cancellationToken)
        {
            var httpContext = _httpContextAccessor.HttpContext;

            string partyUuid = httpContext?.Request.Cookies[PartyCookieHelper.AltinnPartyUuidCookieName];
            string partyId = httpContext?.Request.Cookies[PartyCookieHelper.AltinnPartyIdCookieName];

            if (string.IsNullOrEmpty(partyId))
            {
                // PartyIdCookie is missing -> set it to match partyUuid if available or default to current user
                string setPartyId;

                if (!string.IsNullOrEmpty(partyUuid) && Guid.TryParse(partyUuid, out Guid partyGuid))
                {
                    var actorList = await _userService.GetReporteeListForUser(cancellationToken);
                    var reporteeParty = actorList?.FirstOrDefault(party => party.PartyUuid == partyGuid);
                    setPartyId = reporteeParty?.PartyId > 0 ? reporteeParty.PartyId.ToString() : AuthenticationHelper.GetUserPartyId(httpContext);
                }
                else
                {
                    setPartyId = AuthenticationHelper.GetUserPartyId(httpContext);
                }

                PartyCookieHelper.WritePartyIdCookie(HttpContext.Response, setPartyId, _generalSettings?.Hostname, !_env.IsDevelopment());
            }

            if (string.IsNullOrEmpty(partyUuid))
            {
                // PartyUuidCookie is missing -> set it to match partyId if available or default to current user
                Guid setPartyUuid;

                if (!string.IsNullOrEmpty(partyId) && int.TryParse(partyId, out int partyIdInt))
                {
                    var actorList = await _userService.GetReporteeListForUser(cancellationToken);
                    var reporteeParty = actorList?.FirstOrDefault(party => party.PartyId == partyIdInt);
                    setPartyUuid = reporteeParty?.PartyUuid ?? AuthenticationHelper.GetUserPartyUuid(httpContext);
                }
                else
                {
                    setPartyUuid = AuthenticationHelper.GetUserPartyUuid(httpContext);
                }

                PartyCookieHelper.WritePartyUuidCookie(HttpContext.Response, setPartyUuid.ToString(), _generalSettings?.Hostname, !_env.IsDevelopment());
            }

            return;
        }

        private async Task<bool> ShouldShowAppView(CancellationToken cancellationToken)
        {
            if (User.Identity.IsAuthenticated)
            {
                string languageCode = await SetLanguageCookie(cancellationToken);
                ViewBag.HtmlLang = ToHtmlLang(languageCode);
                await CheckAndSetPartyRepresentationCookies(cancellationToken);
                return true;
            }

            return false;
        }
    }
}
