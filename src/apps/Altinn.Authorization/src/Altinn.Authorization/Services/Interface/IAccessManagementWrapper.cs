using Altinn.Authorization.Api.Contracts.Authorization;
using Altinn.Authorization.Enums;
using Altinn.Platform.Authorization.Models.AccessManagement;

namespace Altinn.Platform.Authorization.Services.Interface;

/// <summary>
/// The service used to map internal delegation change to delegation change events and push them to the event queue.
/// </summary>
public interface IAccessManagementWrapper
{
    /// <summary>
    /// Endpoint to find all delegation changes for a given user, reportee and app/resource context
    /// </summary>
    /// <returns>Input parameter to the request</returns>
    public Task<IEnumerable<DelegationChangeDto>> GetAllDelegationChanges(DelegationChangeInputDto input, CancellationToken cancellationToken = default);

    /// <summary>
    /// Endpoint to find all delegation changes for a given user, reportee and app/resource context
    /// </summary>
    /// <remarks>The answer is cached for five minutes per subject, party, app or resource, access restriction and via-party.</remarks>
    /// <returns>optional funvation pattern for modifying the request sent to Access Management API</returns>
    public Task<IEnumerable<DelegationChangeDto>> GetAllDelegationChanges(CancellationToken cancellationToken = default, params Action<DelegationChangeInputDto>[] actions);

    /// <summary>
    /// Endpoint to get the list of all authorized parties for the authenticated user
    /// </summary>
    /// <returns>Enumerable of all the parties the user have access to</returns>
    /// <exception cref="HttpRequestException">Access Management did not answer with success. <see cref="HttpRequestException.StatusCode"/> is 403 when the token lacks the end user scope.</exception>
    public Task<IEnumerable<AuthorizedPartyDto>> GetAuthorizedParties(CancellationToken cancellationToken = default);

    /// <summary>
    /// Endpoint to get the a specific authorized party for the authenticated user, if the user has access
    /// </summary>
    /// <returns>The party, if the user have access</returns>
    /// <exception cref="HttpRequestException">Access Management did not answer with success. <see cref="HttpRequestException.StatusCode"/> is 403 when the token lacks the end user scope.</exception>
    public Task<AuthorizedPartyDto> GetAuthorizedParty(int partyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Endpoint to find all roles and access packages a given to-party has for a given from-party
    /// </summary>
    /// <returns>Dto response of all role and access package urns</returns>
    public Task<PipResponseDto> GetRolesAndAccessPackages(Guid to, Guid from, AccessRestriction accessRestriction = AccessRestriction.None, string viaPartyOrganizationNumber = null, CancellationToken cancellationToken = default);
}
