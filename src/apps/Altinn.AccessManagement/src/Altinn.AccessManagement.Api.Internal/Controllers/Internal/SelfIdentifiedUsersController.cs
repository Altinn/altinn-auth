using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Mime;
using Altinn.AccessManagement.Core.Constants;
using Altinn.AccessMgmt.Core.Audit;
using Altinn.AccessMgmt.Core.Services.Contracts;
using Altinn.AccessMgmt.PersistenceEF.Utils;
using Altinn.Authorization.Api.Contracts.AccessManagement;
using Altinn.Authorization.ProblemDetails;
using Altinn.Authorization.Xacml.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Altinn.AccessManagement.Api.Internal.Controllers.Internal;

/// <summary>
/// Controller for creating the connection a self-identified user gets at login.
/// Called by Authentication; the route is kept from the former internal connections controller.
/// </summary>
[ApiController]
[Route("accessmanagement/api/v1/internal/connections")]
public class SelfIdentifiedUsersController(IConnectionService connectionService) : ControllerBase
{
    /// <summary>
    /// Adds the self-registered user role from <paramref name="from"/> to <paramref name="to"/> for a self-identified user.
    /// </summary>
    /// <param name="from">The party the role is given from.</param>
    /// <param name="to">The self-identified user that gets the role.</param>
    /// <param name="token">Platform access token; must come from the BFF, or from Register or Authentication.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpPost("selfidentifiedusers")]
    [Authorize(Policy = AuthzConstants.PLATFORM_ACCESSTOKEN_ISSUER_BFF_OR_PLATFORM)]
    [AuditStaticDb(System = AuditDefaults.InternalApi)]
    [ProducesResponseType<AssignmentDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<AltinnProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> PostSelfIdentifiedUsers(
        [FromQuery(Name = "from")][Required] Guid from,
        [FromQuery(Name = "to")][Required] Guid to,
        [FromHeader(Name = "PlatformAccessToken")] string token,
        CancellationToken cancellationToken = default)
    {
        if (!CheckValidAppClaim(token))
        {
            return Unauthorized("Invalid app claim in platform access token.");
        }

        var result = await connectionService.AddSelfRegisteredUserRole(from, to, cancellationToken);
        if (result.IsProblem)
        {
            return result.Problem.ToActionResult();
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Validate app-claim from the platform token
    /// </summary>
    private static bool CheckValidAppClaim(string token)
    {
        if (!string.IsNullOrEmpty(token))
        {
            var handler = new JwtSecurityTokenHandler();
            var jwtSecurityToken = handler.ReadJwtToken(token);

            if (jwtSecurityToken.Issuer.Equals(AuthzConstants.PLATFORM_ACCESSTOKEN_ISSUER_BFF, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var appidentifier = jwtSecurityToken.Claims.FirstOrDefault(c => c.Type == AltinnXacmlConstants.MatchAttributeIdentifiers.AppAttribute);
            string appClaimValue = appidentifier?.Value?.ToLowerInvariant() ?? string.Empty;

            return appClaimValue switch
            {
                "register" => true,
                "authentication" => true,
                _ => false,
            };
        }

        return false;
    }
}
