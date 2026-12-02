using Altinn.AccessManagement.UI.Core.Configuration;
using Altinn.AccessManagement.UI.Core.Helpers;
using Altinn.AccessManagement.UI.Core.Models.AccessManagement;
using Altinn.AccessManagement.UI.Core.Services.Interfaces;
using Altinn.AccessManagement.UI.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Altinn.AccessManagement.UI.Controllers
{
    /// <summary>
    /// Endpoint for changing the active reportee context (sets <c>AltinnPartyId</c> / <c>AltinnPartyUuid</c>
    /// cookies) and redirecting back to a caller-supplied URL. Replaces the legacy Altinn 2
    /// <c>/ui/Reportee/ChangeReporteeAndRedirect</c>.
    /// </summary>
    [Route("accessmanagement/api/v1/reportee")]
    [AutoValidateAntiforgeryTokenIfAuthCookie]
    public class ReporteeController : Controller
    {
        private const string ErrorPagePath = "/accessmanagement/ui/errorpage/reportee";

        private readonly IUserService _userService;
        private readonly GeneralSettings _generalSettings;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<ReporteeController> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="ReporteeController"/> class.
        /// </summary>
        public ReporteeController(
            IUserService userService,
            IOptions<GeneralSettings> generalSettings,
            IWebHostEnvironment env,
            ILogger<ReporteeController> logger)
        {
            _userService = userService;
            _generalSettings = generalSettings.Value;
            _env = env;
            _logger = logger;
        }

        /// <summary>
        /// Sets the reportee cookies for the supplied party (after verifying it is on the user's
        /// reportee list) and redirects to <paramref name="goTo"/> if it is allowed, otherwise
        /// to the configured frontend base URL.
        /// </summary>
        /// <param name="partyUuid">PartyUuid of the desired reportee.</param>
        /// <param name="p">Legacy alias for <paramref name="partyUuid"/> (kept for backwards compatibility with Altinn 2 callers).</param>
        /// <param name="partyId">Numeric PartyId of the desired reportee. Used when <paramref name="partyUuid"/> is not provided.</param>
        /// <param name="goTo">Absolute URL to redirect to after setting cookies. Must point to an allow-listed domain.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        [HttpGet("changeandredirect")]
        [IgnoreAntiforgeryToken]
        [Authorize]
        public async Task<IActionResult> ChangeAndRedirect(
            [FromQuery(Name = "partyUuid")] Guid? partyUuid,
            [FromQuery(Name = "P")] Guid? p,
            [FromQuery(Name = "partyId")] int? partyId,
            [FromQuery(Name = "goTo")] string goTo,
            CancellationToken cancellationToken = default)
        {
            Guid? targetUuid = partyUuid ?? p;
            string fallbackUrl = _generalSettings.FrontendBaseUrl ?? string.Empty;
            string redirectTarget = TryGetSafeRedirectUrl(goTo, out string safeUrl) ? safeUrl : fallbackUrl;

            try
            {
                AuthorizedParty party = await ResolveAuthorizedParty(targetUuid, partyId, cancellationToken);

                if (party == null)
                {
                    _logger.LogInformation("ChangeAndRedirect: party not found in reportee list. partyUuid={PartyUuid} partyId={PartyId}", targetUuid, partyId);
                    return Redirect(ErrorPagePath);
                }

                PartyCookieHelper.WritePartyCookies(Response, party.PartyId, party.PartyUuid, _generalSettings?.Hostname, !_env.IsDevelopment());

                return Redirect(redirectTarget);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "ChangeAndRedirect failed");
                return Redirect(ErrorPagePath);
            }
        }

        /// <summary>
        /// In-app variant of <see cref="ChangeAndRedirect"/> intended for same-origin XHR/fetch from the SPA.
        /// Sets the reportee cookies and returns a status code instead of redirecting.
        /// </summary>
        /// <param name="partyUuid">PartyUuid of the desired reportee.</param>
        /// <param name="partyId">Numeric PartyId of the desired reportee. Used when <paramref name="partyUuid"/> is not provided.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>200 OK on success, 400 Bad Request if no party is supplied, 403 Forbidden if the party is not on the user's reportee list.</returns>
        [HttpPost("change")]
        [Authorize]
        public async Task<IActionResult> Change(
            [FromQuery(Name = "partyUuid")] Guid? partyUuid,
            [FromQuery(Name = "partyId")] int? partyId,
            CancellationToken cancellationToken = default)
        {
            bool hasUuid = partyUuid.HasValue && partyUuid.Value != Guid.Empty;
            bool hasId = partyId.HasValue && partyId.Value > 0;
            if (!hasUuid && !hasId)
            {
                return BadRequest();
            }

            AuthorizedParty party;
            try
            {
                party = await ResolveAuthorizedParty(partyUuid, partyId, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Change failed");
                return StatusCode(500);
            }

            if (party == null)
            {
                return StatusCode(403);
            }

            PartyCookieHelper.WritePartyCookies(Response, party.PartyId, party.PartyUuid, _generalSettings?.Hostname, !_env.IsDevelopment());
            return Ok();
        }

        private async Task<AuthorizedParty> ResolveAuthorizedParty(Guid? partyUuid, int? partyId, CancellationToken cancellationToken)
        {
            List<AuthorizedParty> reporteeList = await _userService.GetReporteeListForUser(cancellationToken);
            if (partyUuid.HasValue && partyUuid.Value != Guid.Empty)
            {
                foreach (AuthorizedParty party in reporteeList)
                {
                    if (party.PartyUuid == partyUuid.Value)
                    {
                        return party;
                    }

                    if (party.Subunits != null && party.Subunits.Count > 0)
                    {
                        foreach (AuthorizedParty subunit in party.Subunits)
                        {
                            if (subunit.PartyUuid == partyUuid.Value)
                            {
                                return subunit;
                            }
                        }
                    }
                }
            }

            if (partyId.HasValue && partyId.Value > 0)
            {
                foreach (AuthorizedParty party in reporteeList)
                {
                    if (party.PartyId == partyId.Value)
                    {
                        return party;
                    }

                    if (party.Subunits != null && party.Subunits.Count > 0)
                    {
                        foreach (AuthorizedParty subunit in party.Subunits)
                        {
                            if (subunit.PartyId == partyId.Value)
                            {
                                return subunit;
                            }
                        }
                    }
                }
            }

            return null;
        }

        private bool TryGetSafeRedirectUrl(string url, out string safeUrl)
        {
            safeUrl = null;

            if (string.IsNullOrWhiteSpace(url))
            {
                return false;
            }

            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri parsed))
            {
                return false;
            }

            if (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps)
            {
                return false;
            }

            List<string> allowed = _generalSettings?.AllowedRedirectDomains;
            if (allowed == null || allowed.Count == 0)
            {
                return false;
            }

            string host = parsed.Host;
            foreach (string domain in allowed)
            {
                if (string.IsNullOrWhiteSpace(domain))
                {
                    continue;
                }

                if (host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
                    host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase))
                {
                    safeUrl = parsed.AbsoluteUri;
                    return true;
                }
            }

            return false;
        }
    }
}
