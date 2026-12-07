using Altinn.AccessManagement.Core.Constants;
using Altinn.AccessMgmt.Core.Services.Contracts;
using Altinn.Authorization.Api.Contracts.AccessManagement.ActivityLog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

namespace Altinn.AccessMgmt.Core.Authorization;

/// <summary>
/// Authorization handler that denies access when an access manager for a person
/// attempts to access the direction given by <see cref="PersonAccessManagerRequirement.Restriction"/>:
/// incoming connections, or requests the person has sent and their activity log.
///
/// Rules:
/// - If the request is not in the restricted direction → succeed
/// - If user IS the party (acting as self) → succeed
/// - If party is a person → fail (an access manager for a person cannot access the restricted direction)
/// - Otherwise → succeed (access managers for organizations retain bidirectional access)
/// </summary>
public class PersonAccessManagerHandler(
    IHttpContextAccessor httpContextAccessor,
    IEntityService entityService) : AuthorizationHandler<PersonAccessManagerRequirement>
{
    private const string ParamParty = "party";
    private const string ParamTo = "to";
    private const string ParamDirection = "direction";

    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PersonAccessManagerRequirement requirement)
    {
        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext is null)
        {
            return;
        }

        var query = httpContext.Request.Query;

        if (!TryGetGuidParam(query, ParamParty, out var party))
        {
            // No party param; let other handlers deal with validation
            context.Succeed(requirement);
            return;
        }

        var isRestricted = requirement.Restriction switch
        {
            PersonAccessManagerRestriction.IncomingConnections => IsFromOthers(query, party),
            PersonAccessManagerRestriction.SentRequests => true,
            PersonAccessManagerRestriction.SentRequestActivity => !IsDirectionTo(query),
            _ => true,
        };

        if (!isRestricted)
        {
            context.Succeed(requirement);
            return;
        }

        // The request is in the restricted direction. The person themselves (AC-1.2) and access
        // managers for organizations keep access; an access manager for a person (AC-2.2), or
        // for a party that cannot be found, does not.
        var userPartyUuid = GetUserPartyUuid(httpContext);
        if (await PersonAccessManagerRule.IsActingForAnotherPerson(entityService, userPartyUuid, party, httpContext.RequestAborted))
        {
            context.Fail();
            return;
        }

        context.Succeed(requirement);
    }

    /// <summary>
    /// Whether the request reads or writes incoming connections. The activity log endpoints carry
    /// the direction as its own parameter (from/to are plain filters there and may equal the party);
    /// the connections endpoints express the from-others direction as to=party. Either form marks
    /// incoming access.
    /// </summary>
    private static bool IsFromOthers(IQueryCollection query, Guid party)
    {
        if (query.TryGetValue(ParamDirection, out var direction))
        {
            var value = direction.ToString();
            return string.Equals(value, "to", StringComparison.OrdinalIgnoreCase) || value == "2";
        }

        return TryGetGuidParam(query, ParamTo, out var to) && party == to;
    }

    /// <summary>
    /// Whether the direction parameter has at least one value and every value is <c>to</c>, by
    /// name or number, as the model binder reads it. Checking every value means a repeated
    /// parameter such as <c>direction=from&amp;direction=to</c> cannot pass as <c>to</c> while
    /// the model binder takes <c>from</c>.
    /// </summary>
    private static bool IsDirectionTo(IQueryCollection query)
    {
        if (!query.TryGetValue(ParamDirection, out var values) || values.Count == 0)
        {
            return false;
        }

        return values.All(v => Enum.TryParse<ActivityLogDirection>(v?.Trim(), ignoreCase: true, out var direction) && direction == ActivityLogDirection.To);
    }

    private static Guid GetUserPartyUuid(HttpContext context)
    {
        var claim = context.User?.Claims.FirstOrDefault(c => c.Type.Equals(AltinnCoreClaimTypes.PartyUuid));
        if (claim is not null && Guid.TryParse(claim.Value, out Guid partyUuid))
        {
            return partyUuid;
        }

        return Guid.Empty;
    }

    private static bool TryGetGuidParam(IQueryCollection query, string paramName, out Guid value)
    {
        if (query.TryGetValue(paramName, out var values) && Guid.TryParse(values.ToString(), out value))
        {
            return true;
        }

        value = Guid.Empty;
        return false;
    }
}
