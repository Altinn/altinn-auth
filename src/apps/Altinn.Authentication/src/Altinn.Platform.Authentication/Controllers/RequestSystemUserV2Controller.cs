using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Altinn.Authorization.ProblemDetails;
using Altinn.Platform.Authentication.Configuration;
using Altinn.Platform.Authentication.Core.Constants;
using Altinn.Platform.Authentication.Core.Models.Parties;
using Altinn.Platform.Authentication.Core.Models.SystemUsers.V2;
using Altinn.Platform.Authentication.Filters;
using Altinn.Platform.Authentication.Model;
using AltinnCore.Authentication.Utils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement.Mvc;

namespace Altinn.Authentication.Controllers;

#nullable enable

/// <summary>
/// Version 2 of the vendor API for system user requests (#5228).
/// </summary>
/// <remarks>
/// <para>
/// Scaffold. The routes, policies and models are in place, but the endpoints answer
/// 501 Not Implemented until validation (#4634) and storage (#4635) are done.
/// </para>
/// <para>
/// The routes for the end user and the BFF (approve, reject, escalate) are shared by v1 and v2,
/// and stay in <see cref="RequestSystemUserController"/>.
/// </para>
/// <para>
/// The controller is behind the feature flag <see cref="FeatureFlags.SystemUserRequestV2"/>.
/// When the flag is off, every route answers 404.
/// </para>
/// </remarks>
[Route("authentication/api/v2/systemuser/request")]
[ApiController]
[ApiExplorerSettings(GroupName = "v2")]
[FeatureGate(FeatureFlags.SystemUserRequestV2)]
public class RequestSystemUserV2Controller : ControllerBase
{
    /// <summary>
    /// Route name for the paginated list of requests for a system.
    /// </summary>
    public const string ROUTE_VENDOR_GET_REQUESTS_BY_SYSTEM_V2 = "v2/vendor/bysystem";

    private readonly GeneralSettings _generalSettings;

    /// <summary>
    /// Initializes a new instance of the <see cref="RequestSystemUserV2Controller"/> class.
    /// </summary>
    public RequestSystemUserV2Controller(IOptions<GeneralSettings> generalSettings)
    {
        _generalSettings = generalSettings.Value;
    }

    /// <summary>
    /// Creates a new system user request with <c>vendorLocked</c>, the lists for the customer's
    /// own organisation, and access sets for clients.
    /// </summary>
    /// <param name="createRequest">The request model, see #4633.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>201 Created with the new request, or 200 OK with an existing active request.</returns>
    [Authorize(Policy = AuthzConstants.POLICY_SCOPE_SYSTEMUSERREQUEST_WRITE)]
    [HttpPost("vendor")]
    [ServiceFilter(typeof(TrimStringsActionFilter))]
    [ProducesResponseType<RequestSystemResponseV2>(StatusCodes.Status201Created)]
    [ProducesResponseType<RequestSystemResponseV2>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<ActionResult<RequestSystemResponseV2>> CreateRequest([FromBody] CreateRequestSystemUserV2 createRequest, CancellationToken cancellationToken = default)
    {
        OrganisationNumber? vendorOrgNo = RetrieveOrgNoFromToken();
        if (vendorOrgNo is null || vendorOrgNo == OrganisationNumber.Empty())
        {
            return Task.FromResult<ActionResult<RequestSystemResponseV2>>(
                ProblemInstance.Create(Altinn.Authentication.Core.Problems.Problem.Vendor_Orgno_NotFound).ToActionResult());
        }

        // TODO(#4634): validate vendorLocked, the lists and the access sets.
        // TODO(#4635): store the request, and return 200 with an existing active request (#4633, "Samme forespørsel sendt på nytt").
        return Task.FromResult(NotImplementedYet());
    }

    /// <summary>
    /// Gets a request by its id. The vendor only sees its own requests.
    /// </summary>
    /// <param name="requestId">The id of the request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The request, with the new fields as the vendor sent them.</returns>
    [Authorize(Policy = AuthzConstants.POLICY_SCOPE_SYSTEMUSERREQUEST_READ)]
    [HttpGet("vendor/{requestId}")]
    [ProducesResponseType<RequestSystemResponseV2>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ActionResult<RequestSystemResponseV2>> GetRequestByGuid(Guid requestId, CancellationToken cancellationToken = default)
    {
        if (!HasVendorOrgNo())
        {
            return Task.FromResult<ActionResult<RequestSystemResponseV2>>(Unauthorized());
        }

        // TODO(#4635): read the request with the new fields.
        return Task.FromResult(NotImplementedYet());
    }

    /// <summary>
    /// Gets a request by the unique combination of system id, organisation number and external reference.
    /// </summary>
    /// <param name="systemId">The id of the registered system.</param>
    /// <param name="orgNo">The organisation number of the customer.</param>
    /// <param name="externalRef">The vendor's own reference.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The request, with the new fields as the vendor sent them.</returns>
    [Authorize(Policy = AuthzConstants.POLICY_SCOPE_SYSTEMUSERREQUEST_READ)]
    [HttpGet("vendor/byexternalref/{systemId}/{orgNo}/{externalRef}")]
    [ProducesResponseType<RequestSystemResponseV2>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ActionResult<RequestSystemResponseV2>> GetRequestByExternalRef(string systemId, string orgNo, string externalRef, CancellationToken cancellationToken = default)
    {
        if (!HasVendorOrgNo())
        {
            return Task.FromResult<ActionResult<RequestSystemResponseV2>>(Unauthorized());
        }

        // TODO(#4635): read the request with the new fields.
        return Task.FromResult(NotImplementedYet());
    }

    /// <summary>
    /// Gets all requests the vendor has for a system it owns, one page at a time.
    /// </summary>
    /// <param name="systemId">The id of the registered system.</param>
    /// <param name="token">Optional continuation token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A page of requests, with a link to the next page.</returns>
    [Authorize(Policy = AuthzConstants.POLICY_SCOPE_SYSTEMUSERREQUEST_READ)]
    [HttpGet("vendor/bysystem/{systemId}", Name = ROUTE_VENDOR_GET_REQUESTS_BY_SYSTEM_V2)]
    [ProducesResponseType<Paginated<RequestSystemResponseV2>>(StatusCodes.Status200OK)]
    public Task<ActionResult<Paginated<RequestSystemResponseV2>>> GetAllRequestsForVendor(
        string systemId,
        [FromQuery(Name = "token")] Opaque<Guid>? token = null,
        CancellationToken cancellationToken = default)
    {
        if (!HasVendorOrgNo())
        {
            return Task.FromResult<ActionResult<Paginated<RequestSystemResponseV2>>>(Unauthorized());
        }

        // TODO(#4635): read the page with the new fields, and build the next link from ROUTE_VENDOR_GET_REQUESTS_BY_SYSTEM_V2.
        return Task.FromResult<ActionResult<Paginated<RequestSystemResponseV2>>>(NotImplementedProblem());
    }

    private ActionResult<RequestSystemResponseV2> NotImplementedYet() => NotImplementedProblem();

    private ObjectResult NotImplementedProblem() => Problem(
        statusCode: StatusCodes.Status501NotImplemented,
        title: "Not implemented",
        detail: "Version 2 of the system user request API is not implemented yet (#5228).");

    private bool HasVendorOrgNo()
    {
        OrganisationNumber? vendorOrgNo = RetrieveOrgNoFromToken();
        return vendorOrgNo is not null && vendorOrgNo != OrganisationNumber.Empty();
    }

    // Same as in RequestSystemUserController. Move to a shared helper when v2 gets services.
    private OrganisationNumber? RetrieveOrgNoFromToken()
    {
        string? token = JwtTokenUtil.GetTokenFromContext(HttpContext, _generalSettings.JwtCookieName);
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        JwtSecurityToken jwtSecurityToken = new(token);
        foreach (Claim claim in jwtSecurityToken.Claims)
        {
            if (claim.Type.Equals("consumer"))
            {
                return OrganisationNumber.CreateFromMaskinPortenToken(claim.Value);
            }
        }

        return null;
    }
}
