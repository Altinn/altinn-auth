using System.Security.Claims;
using Altinn.AccessManagement.Api.Internal.Extensions;
using Altinn.AccessManagement.Api.Internal.Utils;
using Altinn.AccessManagement.Core.Constants;
using Altinn.AccessManagement.Core.Errors;
using Altinn.AccessManagement.Core.Models.Consent;
using Altinn.AccessManagement.Core.Services.Interfaces;
using Altinn.Authorization.ABAC.Xacml.JsonProfile;
using Altinn.Authorization.Api.Contracts.Consent;
using Altinn.Authorization.ProblemDetails;
using Altinn.Common.PEP.Helpers;
using Altinn.Common.PEP.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Altinn.AccessManagement.Api.Internal.Controllers.Bff
{
    /// <summary>
    /// API controller for managing consent information for end users.
    /// All endpoints are accessible only from the Altinn Portal to ensure that end users are properly informed about the details of their consents.
    /// The controller enforces the portal scope for authorization to access its methods.
    /// </summary>
    [Route("accessmanagement/api/v1/bff")]
    [ApiController]
    public class ConsentController(IConsent ConsentService, IPDP Pdp) : ControllerBase
    {
        private readonly string consentSystemResource = "altinn_access_management_consent";

        /// <summary>
        /// Get a specific consent request.
        /// Requires the following.
        /// User is authenticated
        /// User is authorized to delegate the rights that are requested, and is the required delegator when one is set
        /// User has read access to the system resource altinn_access_management_consent for the party that is requested to consent (from party)
        /// </summary>
        [HttpGet]
        [Authorize(Policy = AuthzConstants.SCOPE_PORTAL_ENDUSER)]
        [Route("consentrequests/{requestId}", Name = "bffgetconsentrequest")]
        public async Task<IActionResult> GetConsentRequest([FromRoute] Guid requestId, CancellationToken cancellationToken = default)
        {
            Guid? performedBy = UserUtil.GetUserUuid(User);
            if (performedBy == null)
            {
                return Unauthorized();
            }

            Core.Models.Consent.ConsentPartyUrn performedByParty = Core.Models.Consent.ConsentPartyUrn.PartyUuid.Create(performedBy.Value);

            Result<ConsentRequestDetails> consentRequest = await ConsentService.GetRequest(requestId, performedByParty, true, cancellationToken);
            if (consentRequest.IsProblem)
            {
                return consentRequest.Problem.ToActionResult();
            }

            // Check if the user is authorized to view the consent request. Requires read access to the consent system resource for the from party.
            if (consentRequest.Value.From.IsPartyUuid(out Guid resourePartUuuid))
            {
                bool isAuthorized = await AuthorizeResourceAccess(consentSystemResource, resourePartUuuid, User, "read");

                if (isAuthorized)
                {
                    return Ok(consentRequest.Value.ToConsentRequestDetailsBFF());
                }
            }

            return Forbid();
        }

        /// <summary>
        /// Get the count of consent requests for a given party and status.
        /// Requires read access to the system resource altinn_access_management_consent for the party; otherwise 401.
        /// </summary>
        [HttpGet]
        [Authorize(Policy = AuthzConstants.SCOPE_PORTAL_ENDUSER)]
        [Route("consentrequests/count/{partyUuid}")]
        public async Task<IActionResult> GetConsentRequestCount([FromRoute] Guid partyUuid, [FromQuery] Core.Models.Consent.ConsentRequestStatusType status, CancellationToken cancellationToken = default)
        {
            Guid? performedBy = UserUtil.GetUserUuid(User);
            if (performedBy == null)
            {
                return Unauthorized();
            }

            bool isAuthorized = await AuthorizeResourceAccess(consentSystemResource, partyUuid, User, "read");
            if (!isAuthorized)
            {
                return Unauthorized();
            }

            Result<int> count = await ConsentService.GetConsentRequestCountForParty(partyUuid, status, cancellationToken);
            if (count.IsProblem)
            {
                return count.Problem.ToActionResult();
            }

            return Ok(count.Value);
        }

        /// <summary>
        /// Get the list of consent requests for a given party.
        /// Requires read access to the system resource altinn_access_management_consent for the party; otherwise 401.
        /// </summary>
        [HttpGet]
        [Authorize(Policy = AuthzConstants.SCOPE_PORTAL_ENDUSER)]
        [Route("consentrequests/list/{partyUuid}", Name = "requestlist")]
        public async Task<IActionResult> RequestList([FromRoute] Guid partyUuid, CancellationToken cancellationToken = default)
        {
            Guid? performedBy = UserUtil.GetUserUuid(User);
            if (performedBy == null)
            {
                return Unauthorized();
            }

            // Check if the user is authorized to list the consent requests. Requires read access to the consent system resource for the party.
            bool isAuthorized = await AuthorizeResourceAccess(consentSystemResource, partyUuid, User, "read");
            if (!isAuthorized)
            {
                return Unauthorized();
            }

            Result<List<ConsentRequestDetails>> consentRequest = await ConsentService.GetRequestsForParty(partyUuid, true, cancellationToken);
            if (consentRequest.IsProblem)
            {
                return consentRequest.Problem.ToActionResult();
            }

            return Ok(consentRequest.Value);
        }

        /// <summary>
        /// Get a specific consent.
        /// Requires the following.
        /// User is authenticated
        /// User has read access to the system resource altinn_access_management_consent for the party that gave the consent (from party)
        /// </summary>
        [HttpGet]
        [Authorize(Policy = AuthzConstants.SCOPE_PORTAL_ENDUSER)]
        [Route("consents/{consentId}/")]
        public async Task<IActionResult> GetConsent([FromRoute] Guid consentId, CancellationToken cancellationToken = default)
        {
            Guid? performedBy = UserUtil.GetUserUuid(User);
            if (performedBy == null)
            {
                return Unauthorized();
            }

            Result<Consent> consent = await ConsentService.GetConsent(consentId, cancellationToken);
            if (consent.IsProblem)
            {
                consent.Problem.ToActionResult();
            }

            // Check if the user is authorized to view the consent. Requires read access to the consent system resource for the from party.
            if (consent.Value != null && consent.Value.From.IsPartyUuid(out Guid resourePartUuuid))
            {
                bool isAuthorized = await AuthorizeResourceAccess(consentSystemResource, resourePartUuuid, User, "read");

                if (isAuthorized)
                {
                    return Ok(consent.Value);
                }
            }

            return Forbid();
        }

        /// <summary>
        /// Endpoint to approve a consent request
        /// The authenticated user must fulfill the requirements to approve the request.
        /// - Be authorized to delegate the requested rights, and be the required delegator when one is set
        /// - Have write access to the system resource altinn_access_management_consent for the party that is requested to consent (from party)
        /// </summary>
        [HttpPost]
        [Authorize(Policy = AuthzConstants.SCOPE_PORTAL_ENDUSER)]
        [Route("consentrequests/{requestId}/accept")]
        public async Task<IActionResult> Accept(Guid requestId, [FromBody] ConsentContextDto context, CancellationToken cancellationToken = default)
        {
            Guid? performedBy = UserUtil.GetUserUuid(User);
            if (performedBy == null)
            {
                return Unauthorized();
            }

            if (context == null)
            {
                return BadRequest("Consent context is required");
            }

            Core.Models.Consent.ConsentPartyUrn performedByParty = Core.Models.Consent.ConsentPartyUrn.PartyUuid.Create(performedBy.Value);
            Result<ConsentRequestDetails> consentRequest = await ConsentService.GetRequest(requestId, performedByParty, true, cancellationToken);
            if (consentRequest.IsProblem)
            {
                return consentRequest.Problem.ToActionResult();
            }

            // Check if the user is authorized to accept consent requests for the from party. Requires write access to the consent system resource.
            if (consentRequest.Value.From.IsPartyUuid(out Guid resourePartUuuid))
            {
                bool isAuthorized = await AuthorizeResourceAccess(consentSystemResource, resourePartUuuid, User, "write");

                if (!isAuthorized)
                {
                    return Forbid();
                }
            }

            if (consentRequest.Value.ValidTo < DateTimeOffset.Now)
            {
                ValidationProblemBuilder validationErrorsBuilder = default;
                validationErrorsBuilder.Add(ValidationErrors.TimeNotInFuture, "ValidTo");
                if (validationErrorsBuilder.TryBuild(out var beforeErrorREsult))
                {
                    return beforeErrorREsult.ToActionResult();
                }
            }

            ConsentContext consentContext = context.ToConsentContext();

            consentRequest = await ConsentService.AcceptRequest(requestId, performedBy.Value, consentContext, cancellationToken);

            if (consentRequest.IsProblem)
            {
                return consentRequest.Problem.ToActionResult();
            }

            return Ok(consentRequest.Value.ToConsentRequestDetailsBFF());
        }

        /// <summary>
        /// Endpoint to reject a consent request
        /// The authenticated user must fulfill the requirements to reject the request.
        /// - Be authorized to delegate the requested rights, and be the required delegator when one is set
        /// - Have write access to the system resource altinn_access_management_consent for the party that is requested to consent (from party)
        /// </summary>
        [HttpPost]
        [Authorize(Policy = AuthzConstants.SCOPE_PORTAL_ENDUSER)]
        [Route("consentrequests/{requestId}/reject")]
        public async Task<IActionResult> Reject(Guid requestId, CancellationToken cancellationToken = default)
        {
            Guid? performedBy = UserUtil.GetUserUuid(User);
            if (performedBy == null)
            {
                return Unauthorized();
            }

            Core.Models.Consent.ConsentPartyUrn performedByParty = Core.Models.Consent.ConsentPartyUrn.PartyUuid.Create(performedBy.Value);
            Result<ConsentRequestDetails> consentRequest = await ConsentService.GetRequest(requestId, performedByParty, true, cancellationToken);
            if (consentRequest.IsProblem)
            {
                return consentRequest.Problem.ToActionResult();
            }

            // Check if the user is authorized to reject consent requests for the from party. Requires write access to the consent system resource.
            if (consentRequest.Value.From.IsPartyUuid(out Guid resourePartUuuid))
            {
                bool isAuthorized = await AuthorizeResourceAccess(consentSystemResource, resourePartUuuid, User, "write");

                if (!isAuthorized)
                {
                    return Forbid();
                }
            }

            consentRequest = await ConsentService.RejectRequest(requestId, performedBy.Value, cancellationToken);

            if (consentRequest.IsProblem)
            {
                return consentRequest.Problem.ToActionResult();
            }

            return Ok(consentRequest.Value.ToConsentRequestDetailsBFF());
        }

        /// <summary>
        /// Endpoint to revoke an accepted consent
        /// The authenticated user must have write access to the system resource altinn_access_management_consent
        /// for the party that gave the consent (from party).
        /// </summary>
        [HttpPost]
        [Authorize(Policy = AuthzConstants.SCOPE_PORTAL_ENDUSER)]
        [Route("consents/{consentId}/revoke")]
        public async Task<IActionResult> Revoke(Guid consentId, CancellationToken cancellationToken = default)
        {
            Guid? performedBy = UserUtil.GetUserUuid(User);
            if (performedBy == null)
            {
                return Unauthorized();
            }

            Result<Consent> consent = await ConsentService.GetConsent(consentId, cancellationToken);
            if (consent.IsProblem)
            {
                consent.Problem.ToActionResult();
            }

            // Check if the user is authorized to revoke the consent. Requires write access to the consent system resource for the from party.
            if (consent.Value != null && consent.Value.From.IsPartyUuid(out Guid resourePartUuuid))
            {
                bool isAuthorized = await AuthorizeResourceAccess(consentSystemResource, resourePartUuuid, User, "write");

                if (!isAuthorized)
                {
                    return Forbid();
                }
            }

            Result<ConsentRequestDetails> result = await ConsentService.RevokeConsent(consentId, performedBy.Value, cancellationToken);

            if (result.IsProblem)
            {
                return result.Problem.ToActionResult();
            }

            return Ok(result.Value);
        }

        private async Task<bool> AuthorizeResourceAccess(string resource, Guid resourceParty, ClaimsPrincipal userPrincipal, string action)
        {
            XacmlJsonRequestRoot request = DecisionHelper.CreateDecisionRequestForResourceRegistryResource(resource, resourceParty, userPrincipal, action);
            XacmlJsonResponse response = await Pdp.GetDecisionForRequest(request);

            if (response?.Response == null)
            {
                throw new InvalidOperationException("response");
            }

            if (!DecisionHelper.ValidatePdpDecision(response.Response, userPrincipal))
            {
                return false;
            }

            return true;
        }
    }
}
