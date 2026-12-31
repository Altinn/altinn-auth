using System.Net;
using Altinn.Authorization.ProblemDetails;

namespace Altinn.AccessManagement.Core.Errors;

/// <summary>
/// Problem descriptors for Register.
/// </summary>
public static class Problems
{
    private static readonly ProblemDescriptorFactory _factory
        = ProblemDescriptorFactory.New("AM");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor NotAuthorizedForConsentRequest { get; }
        = _factory.Create(0, HttpStatusCode.Forbidden, "Not authorized for consent");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor ConsentNotFound { get; }
    = _factory.Create(1, HttpStatusCode.NotFound, "Consent not found");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor ConsentCantBeAccepted { get; }
    = _factory.Create(2, HttpStatusCode.BadRequest, "Consent have wrong status to be consented");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor InvalidOrganizationIdentifier { get; }
    = _factory.Create(3, HttpStatusCode.BadRequest, "Unknown organization. Could not be found");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor InvalidPersonIdentifier { get; }
    = _factory.Create(4, HttpStatusCode.BadRequest, "Unknown person. Could not be found");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor InvalidConsentResource { get; }
    = _factory.Create(5, HttpStatusCode.BadRequest, "Invalid consent resource");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor UnknownConsentMetadata { get; }
    = _factory.Create(6, HttpStatusCode.BadRequest, "Invalid consent metadata");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor MissingMetadataValue { get; }
    = _factory.Create(7, HttpStatusCode.BadRequest, "Missing metadata value");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor MissingMetadata { get; }
    = _factory.Create(8, HttpStatusCode.BadRequest, "Missing metadata");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor InvalidResourceCombination { get; }
    = _factory.Create(9, HttpStatusCode.BadRequest, "Invalid resource combination");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor ConsentCantBeRevoked { get; }
     = _factory.Create(10, HttpStatusCode.BadRequest, "Consent cant be revoked.Wrong status");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor ConsentRevoked { get; }
    = _factory.Create(11, HttpStatusCode.BadRequest, $"Consent is revoked");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor MissMatchConsentParty { get; }
    = _factory.Create(12, HttpStatusCode.BadRequest, $"The consented party does not match the party requested");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor ConsentExpired { get; }
    = _factory.Create(13, HttpStatusCode.BadRequest, $"Consent is expired");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor ConsentNotAccepted { get; }
    = _factory.Create(14, HttpStatusCode.BadRequest, $"Consent is not accepted");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor ConsentCantBeRejected { get; }
    = _factory.Create(15, HttpStatusCode.BadRequest, $"Consent cant be rejected. Wrong status");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor ConsentWithIdAlreadyExist { get; }
    = _factory.Create(16, HttpStatusCode.BadRequest, $"Consent with id already exist");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor UnsupportedEntityType { get; }
    = _factory.Create(17, HttpStatusCode.BadRequest, $"The Entitytype is not supported");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor EntityTypeNotFound { get; }
    = _factory.Create(18, HttpStatusCode.BadRequest, $"The Entitytype is not found");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor EntityVariantNotFoundOrInvalid { get; }
    = _factory.Create(19, HttpStatusCode.BadRequest, $"The EntityVariant is not found or not valid for the given EntityType");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor MissingRightHolder { get; }
    = _factory.Create(20, HttpStatusCode.BadRequest, "Missing rightholder");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor ConnectionEntitiesDoNotExist { get; }
    = _factory.Create(21, HttpStatusCode.BadRequest, "From and to parties do not exists.");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor MissingConnection { get; }
    = _factory.Create(22, HttpStatusCode.BadRequest, "Operation can not be completed, because it requires an existing connection between the parties.");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor PartyNotFound { get; }
    = _factory.Create(23, HttpStatusCode.BadRequest, $"The provided identifier cannot be found as a valid party for the operation.");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor PersonInputRequiredForPersonAssignment { get; }
    = _factory.Create(24, HttpStatusCode.BadRequest, "Target party is a person. Include a PersonInput object in the request body with both personIdentifier and lastName to perform this operation.");

    public static ProblemDescriptor AgentHasExistingDelegations { get; }
        = _factory.Create(25, HttpStatusCode.BadRequest, "Agent has existing delegations.");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor PersonLookupFailedToManyErrors { get; }
    = _factory.Create(26, HttpStatusCode.TooManyRequests, "There has been too many failed lookups");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor InvalidResource { get; }
    = _factory.Create(27, HttpStatusCode.BadRequest, "The resource is invalid");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor NotAuthorizedForDelegationRequest { get; }
    = _factory.Create(28, HttpStatusCode.BadRequest, "Not authorized for delegation");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor DelegationPolicyRuleWriteFailed { get; }
    = _factory.Create(29, HttpStatusCode.InternalServerError, "The delegation failed");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor AssignmentNotFound { get; }
    = _factory.Create(30, HttpStatusCode.InternalServerError, "The assignment was not found");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor RequestNotFound { get; }
    = _factory.Create(31, HttpStatusCode.NotFound, "The request was not found");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor RequestCreationFailed { get; }
    = _factory.Create(32, HttpStatusCode.InternalServerError, "Failed to create request");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor MissingRightKey { get; }
    = _factory.Create(33, HttpStatusCode.BadRequest, "No right key provided");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor PackageDelegationNotAuthorized { get; }
    = _factory.Create(34, HttpStatusCode.Forbidden, "Service owner is not authorized to delegate this access package");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor PackageNotFound { get; }
    = _factory.Create(35, HttpStatusCode.BadRequest, "Unknown Access Package");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor InvalidRightKey { get; }
    = _factory.Create(36, HttpStatusCode.BadRequest, "Policy does not contain all rightkeys in delegation request");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor PackageNotAvailableForEntity { get; }
    = _factory.Create(37, HttpStatusCode.BadRequest, "The from entity does not match the package entity requirement");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor PackageNotRevocableFromAssignment { get; }
    = _factory.Create(38, HttpStatusCode.BadRequest, "The package is not delegated by the entity trying to revoke so it is denied");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor InvalidRoleCode { get; }
    = _factory.Create(39, HttpStatusCode.BadRequest, "The provided rolecode was not found");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor RoleAssignmentNotRevocable { get; }
    = _factory.Create(40, HttpStatusCode.BadRequest, "Given the rules for revocation this role could not be revoked");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor DelegationCheckFailureInvalidPackage { get; }
    = _factory.Create(41, HttpStatusCode.BadRequest, "One or more of the provided packages are either invalid or not eligible for delegation by the type of from-party of the delegation.");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor ResourceNotDelegable { get; }
    = _factory.Create(42, HttpStatusCode.BadRequest, "The resource is not available for delegation");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor SsnNotFound { get; }
    = _factory.Create(43, HttpStatusCode.BadRequest, "The SSN was not found");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor IdPortenAuthorizationBadRequest { get; }
    = _factory.Create(44, HttpStatusCode.BadRequest, "Invalid request to IdPorten authorization service");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor IdPortenAuthorizationUnauthorized { get; }
    = _factory.Create(45, HttpStatusCode.Unauthorized, "Unauthorized request to IdPorten authorization service");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor IdPortenAuthorizationForbidden { get; }
    = _factory.Create(46, HttpStatusCode.Forbidden, "The web API is disabled");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor IdPortenAuthorizationInternalServerError { get; }
    = _factory.Create(47, HttpStatusCode.InternalServerError, "An internal server error occurred while processing the IdPorten authorization request");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor ResourceDelegationNotAuthorized { get; }
    = _factory.Create(48, HttpStatusCode.Forbidden, "Service owner is not authorized to delegate this resource");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor ResourceNotRevocableFromAssignment { get; }
    = _factory.Create(49, HttpStatusCode.BadRequest, "The resource is not delegated by the entity trying to revoke so it is denied");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor ResourceDelegationChangedByOther { get; }
    = _factory.Create(50, HttpStatusCode.BadRequest, "The resource is already delegated between these parties by someone other than the service owner. The delegation can only be changed by the party itself.");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor SystemUserRequestNotAllowed { get; }
    = _factory.Create(51, HttpStatusCode.Forbidden, "This access request is not allowed for the given parties.");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor ConcurrentPersistenceConflict { get; }
    = _factory.Create(52, HttpStatusCode.Conflict, "The same data was changed by another request at the same time. Try again.");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor SelfDelegationNotAllowed { get; }
    = _factory.Create(53, HttpStatusCode.BadRequest, "A party cannot delegate to itself.");

    /// <summary>
    /// Gets a <see cref="ProblemDescriptor"/> for a resource request that would replace a pending request for the
    /// same resource with other rights. The pending request must be withdrawn before a new one is sent, or, in
    /// version 2 of the enduser API, updated. The extension <c>requestId</c> holds the id of the pending request.
    /// </summary>
    public static ProblemDescriptor PendingRequestWithOtherRightKeys { get; }
    = _factory.Create(54, HttpStatusCode.Conflict, "A pending request for this resource already exists with other rights. Withdraw it before sending a new request.");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor FromPartyNotOnAccessList { get; }
    = _factory.Create(55, HttpStatusCode.BadRequest, "The resource has AccessListMode enabled, and the party has not been added to any access list tied to the resource. Add the party to a relevant access list before delegating.");

    /// <summary>Gets a <see cref="ProblemDescriptor"/>.</summary>
    public static ProblemDescriptor IdPortenAuthorizationNotFound { get; }
    = _factory.Create(56, HttpStatusCode.NotFound, "The IdPorten authorization was not found");
}
