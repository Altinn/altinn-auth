using Altinn.Authorization.Integration.Samarbeidsportalen;
using Altinn.Authorization.ProblemDetails;
using Altinn.Authorization.ServiceDefaults;
using Altinn.Authorization.Xacml.Constants;
using Altinn.Platform.Events.Formatters;
using Altinn.ResourceRegistry.Core.Constants;
using Altinn.ResourceRegistry.Core.Errors;
using Altinn.ResourceRegistry.Core.Extensions;
using Altinn.ResourceRegistry.Core.Helpers;
using Altinn.ResourceRegistry.Core.Models;
using Altinn.ResourceRegistry.Core.ServiceOwners;
using Altinn.ResourceRegistry.Core.Services.Interfaces;
using Altinn.ResourceRegistry.Extensions;
using Altinn.ResourceRegistry.Filters;
using Altinn.ResourceRegistry.Models;
using Altinn.ResourceRegistry.Utils;
using Azure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.FeatureManagement;

namespace Altinn.ResourceRegistry.Controllers
{
    /// <summary>
    /// Controller responsible for all operations for managing resources in the resource registry
    /// </summary>
    [Route("resourceregistry/api/v1/resource")]
    [ApiController]
    public class ResourceController : ControllerBase
    {
        private readonly IResourceRegistry _resourceRegistry;
        private readonly ILogger<ResourceController> _logger;
        private readonly AltinnServiceDescriptor _serviceDescriptor;
        private readonly IServiceOwnerService _serviceOwnerService;
        private readonly IFeatureManager _featureManager;
        private readonly IScopePrefixValidator _scopePrefixValidator;

        /// <summary>
        /// Initializes a new instance of the <see cref="ResourceController"/> controller.
        /// </summary>
        public ResourceController(
            IResourceRegistry resourceRegistry,
            ILogger<ResourceController> logger,
            AltinnServiceDescriptor serviceDescriptor,
            IServiceOwnerService serviceOwnerService,
            IFeatureManager featureManager,
            IScopePrefixValidator scopePrefixValidator)
        {
            _resourceRegistry = resourceRegistry;
            _logger = logger;
            _serviceDescriptor = serviceDescriptor;
            _serviceOwnerService = serviceOwnerService;
            _featureManager = featureManager;
            _scopePrefixValidator = scopePrefixValidator;
        }

        /// <summary>
        /// List of all resources
        /// </summary>
        /// <param name="includeApps">Include App resources</param>
        /// <param name="includeMigratedApps">Include migrated apps from A1/A2</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/></param>
        /// <returns></returns>
        [HttpGet("resourcelist")]
        [Produces("application/json")]
        public async Task<List<ServiceResource>> ResourceList(
            bool includeApps = true,
            bool includeMigratedApps = false,
            CancellationToken cancellationToken = default)
        {
            return await _resourceRegistry.GetResourceList(includeApps, includeExpired: false, includeMigratedApps, includeAllVersions: false, cancellationToken);
        }

        /// <summary>
        /// List of all resources
        /// </summary>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/></param>
        /// <returns></returns>
        [HttpGet("export")]
        [Produces(RdfOutputFormatter.RDFMimeType)]
        public async Task<string> Export(CancellationToken cancellationToken)
        {
            ResourceSearch search = new ResourceSearch();
            List<ServiceResource> serviceResources = await _resourceRegistry.Search(search, false, cancellationToken);
            string rdfString = RdfUtil.CreateRdf(serviceResources);
            return rdfString;
        }

        /// <summary>
        /// Gets a single resource by its resource identifier if it exists in the resource registry
        /// </summary>
        /// <param name="id">The resource identifier to retrieve</param>
        /// <param name="versionId">The version identifier to retrieve</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/></param>
        /// <returns>ServiceResource</returns>
        [HttpGet("{id}")]
        [Produces("application/json")]
        public async Task<ActionResult<ServiceResource>> Get(string id, int? versionId, CancellationToken cancellationToken)
        {
            ServiceResource resource = await _resourceRegistry.GetResource(id, versionId, cancellationToken);

            if (resource == null && id.StartsWith(ResourceConstants.APPLICATION_RESOURCE_PREFIX))
            {
                // App not registered as a resource: resolve it directly from application storage instead of
                // the cached resource list, so a freshly published app is returned immediately rather than
                // 404 until the list cache expires. Only 404 when the app is missing from Storage as well.
                string[] parts = id.Split('_', 3);
                if (parts.Length == 3)
                {
                    ServiceResource appResource = await _resourceRegistry.GetAppResource(parts[1], parts[2], cancellationToken);
                    if (appResource != null)
                    {
                        return Ok(appResource);
                    }
                }
            }

            if (resource == null)
            {
                return NotFound();
            }

            return Ok(resource);
        }

        /// <summary>
        /// Creates a service resource in the resource registry if it pass all validation checks
        /// </summary>
        /// <param name="serviceResource">Service resource model to create in the resource registry</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/></param>
        /// <returns>ActionResult describing the result of the operation</returns>
        [SuppressModelStateInvalidFilter]
        [HttpPost]
        [Authorize(Policy = AuthzConstants.POLICY_SCOPE_RESOURCEREGISTRY_WRITE)]
        [Produces("application/json")]
        [Consumes("application/json")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
        public async Task<ActionResult> Post([ValidateNever] ServiceResource serviceResource, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            TrimOrganizationNumber(serviceResource);

            // Validate Resource
            if (!ServiceResourceHelper.ValidateResource(serviceResource, await GetServiceOwnerOrgCode(serviceResource, cancellationToken), true, out Dictionary<string, List<string>> message))
            {
                foreach (KeyValuePair<string, List<string>> kvp in message)
                {
                    foreach (string validationMessage in kvp.Value)
                    {
                        ModelState.AddModelError(kvp.Key, validationMessage);
                    }
                }

                return ValidationProblem(ModelState);
            }

            try
            {
                serviceResource.Identifier.AsFilePath();
            }
            catch
            {
                return BadRequest(
                    $"Invalid resource identifier. Cannot be empty or contain any of the characters: {string.Join(", ", Path.GetInvalidFileNameChars())}");
            }

            if (!AuthorizationUtil.HasWriteAccess(serviceResource.HasCompetentAuthority?.Organization, User))
            {
                return Forbid();
            }

            if (await CheckScopePrefixes(serviceResource, cancellationToken) is { } prefixError)
            {
                return prefixError;
            }

            try
            {
                await _resourceRegistry.CreateResource(serviceResource, cancellationToken);
                return Created("/resourceregistry/api/v1/resource/" + serviceResource.Identifier, null);
            }
            catch (Exception e)
            {
                return e.Message.Contains("duplicate key value violates unique constraint")
                    ? Conflict($"The Resource already exist: {serviceResource.Identifier}")
                    : StatusCode(500, e.Message);
            }
        }

        /// <summary>
        /// Updates a service resource in the resource registry if it pass all validation checks
        /// </summary>
        /// <param name="id">Resource ID</param>
        /// <param name="serviceResource">Service resource model for update in the resource registry</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/></param>
        /// <returns>ActionResult describing the result of the operation</returns>
        [SuppressModelStateInvalidFilter]
        [HttpPut("{id}")]
        [Authorize(Policy = AuthzConstants.POLICY_SCOPE_RESOURCEREGISTRY_WRITE)]
        [Produces("application/json")]
        [Consumes("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
        public async Task<ActionResult> Put(string id, ServiceResource serviceResource, CancellationToken cancellationToken)
        {
            ServiceResource currentResource = await _resourceRegistry.GetResource(id, null, cancellationToken);

            if (currentResource == null)
            {
                return NotFound();
            }

            if (id != serviceResource.Identifier)
            {
                return BadRequest("Id in path does not match ID in resource");
            }

            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            TrimOrganizationNumber(serviceResource);

            // Validate Resource
            if (!ServiceResourceHelper.ValidateResource(serviceResource, await GetServiceOwnerOrgCode(serviceResource, cancellationToken), false, out Dictionary<string, List<string>> message))
            {
                foreach (KeyValuePair<string, List<string>> kvp in message)
                {
                    foreach (string validationMessage in kvp.Value)
                    {
                        ModelState.AddModelError(kvp.Key, validationMessage);
                    }
                }

                return ValidationProblem(ModelState);
            }

            if (!AuthorizationUtil.HasWriteAccess(serviceResource.HasCompetentAuthority?.Organization, User))
            {
                return Forbid();
            }

            if (await CheckScopePrefixes(serviceResource, cancellationToken) is { } prefixError)
            {
                return prefixError;
            }

            try
            {
                // Null when the resource was deleted after it was read above.
                if (await _resourceRegistry.UpdateResource(serviceResource, cancellationToken) is null)
                {
                    return NotFound();
                }

                return Ok();
            }
            catch (Exception e)
            {
                return e.Message.Contains("duplicate key value violates unique constraint") ? BadRequest($"The Resource already exist: {serviceResource.Identifier}") : StatusCode(500, e.Message);
            }
        }

        /// <summary>
        /// Returns the XACML policy for a resource in resource registry.
        /// </summary>
        /// <param name="id">Resource Id</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/></param>
        /// <returns></returns>
        [HttpGet("{id}/policy")]
        public async Task<ActionResult> GetPolicy(string id, CancellationToken cancellationToken)
        {
            ServiceResource resource = await _resourceRegistry.GetResource(id, null, cancellationToken);
            if (id.StartsWith(ResourceConstants.APPLICATION_RESOURCE_PREFIX))
            {
                string[] idParts = id.Split('_');

                // Scenario for app imported in to resource registry
                if (idParts.Length == 3)
                {
                    string org = idParts[1];
                    string app = idParts[2];

                    Stream appStream = await _resourceRegistry.GetAppPolicy(org, app, cancellationToken);

                    if (appStream == null)
                    {
                        return NotFound("Unable to find requested policy");
                    }

                    return File(appStream, "text/xml", "policy.xml");
                }
            }

            if (resource == null)
            {
                return NotFound("Unable to find resource");
            }

            Stream dataStream = await _resourceRegistry.GetPolicy(resource.Identifier, cancellationToken);

            if (dataStream == null)
            {
                return NotFound("Unable to find requested policy");
            }

            return File(dataStream, "text/xml", "policy.xml");
        }

        /// <summary>
        /// Returns a list of subjects from rules in policy
        /// </summary>
        /// <param name="id">Resource Id</param>
        /// <param name="reloadFromXacml">Defines if subjects should be reloaded from Xacml</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/></param>
        /// <returns>Subjects in policy</returns>
        [HttpGet("{id}/policy/subjects")]
        [Produces("application/json")]
        [Consumes("application/json")]
        public async Task<ActionResult<Paginated<AttributeMatchV2>>> FindSubjectsInPolicy(string id, bool? reloadFromXacml = null, CancellationToken cancellationToken = default)
        {
            if (reloadFromXacml.HasValue && reloadFromXacml.Value)
            {
                ServiceResource serviceResource = await _resourceRegistry.GetResource(id, null, cancellationToken);
                if (serviceResource != null)
                {
                    await _resourceRegistry.UpdateResourceSubjectsFromResourcePolicy(serviceResource, cancellationToken);
                }
                else if (id.StartsWith(ResourceConstants.APPLICATION_RESOURCE_PREFIX))
                {
                    // Scenario for app not loaded in to resource registry. Need to match pattern app_{org}_{app}
                    string[] idValues = id.Split('_');
                    if (idValues.Length == 3)
                    {
                        string org = idValues[1];
                        string app = idValues[2];
                        await _resourceRegistry.UpdateResourceSubjectsFromAppPolicy(org, app, cancellationToken);
                    }
                }
            }

            List<ResourceSubjects> resourceSubjects = await _resourceRegistry.FindSubjectsForResources([$"{AltinnXacmlConstants.MatchAttributeIdentifiers.ResourceRegistryAttribute}:{id}"], cancellationToken);
            if (resourceSubjects == null || resourceSubjects.Count == 0)
            {
                return new NotFoundResult();
            }

            return Paginated.Create(resourceSubjects[0].Subjects, null);
        }

        /// <summary>
        /// Returns a list of flattenrules that only contains on subject, action and resource per rule
        /// </summary>
        [HttpGet("{id}/policy/rules")]
        [Produces("application/json")]
        [Consumes("application/json")]
        public async Task<ActionResult<List<PolicyRuleDTO>>> GetFlattenRules(string id, CancellationToken cancellationToken = default)
        {
            List<PolicyRule> policyRule = await _resourceRegistry.GetFlattenPolicyRules(id, cancellationToken);

            if (policyRule != null)
            {
                return Ok(PolicyRuleDTO.MapFrom(policyRule));
            }

            return new NotFoundResult();
        }

        /// <summary>
        /// Returns a list of rights for a resource. A right is a combination of resource and action. The response list the subjects in policy that is granted the right.
        /// Response is grouped by right.
        /// </summary>
        [HttpGet("{id}/policy/rights")]
        [Produces("application/json")]
        [Consumes("application/json")]
        public async Task<ActionResult<List<PolicyRightsDTO>>> GetRights(string id, CancellationToken cancellationToken = default)
        {
            List<PolicyRight> resourceAction = await _resourceRegistry.GetPolicyRights(id, cancellationToken);

            if (resourceAction != null)
            {
                return Ok(PolicyRightsDTO.MapFrom(resourceAction));
            }

            return new NotFoundResult();
        }

        /// <summary>
        /// Returns a list of Subject resources. For each which subject and then a list of all resources that are connected.
        /// </summary>
        /// <param name="subjects">List of subjects for resource information is needed</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/></param>
        /// <returns>Resources where subjects have rights</returns>
        [HttpPost("bysubjects/")]
        [Produces("application/json")]
        [Consumes("application/json")]
        public async Task<Paginated<SubjectResources>> FindResourcesForSubjects(List<string> subjects, CancellationToken cancellationToken)
        {
            List<SubjectResources> resources = await _resourceRegistry.FindResourcesForSubjects(subjects, cancellationToken);
            return Paginated.Create(resources, null);
        }

        /// <summary>
        /// Creates or overwrites the existing XACML policy for the resource, if it pass all validation checks.
        /// The XACML policy must define at least a subject and resource, and will be used to restrict access for the resource.
        /// </summary>
        /// <param name="id">The resource identifier to store the policy for</param>
        /// <param name="policyFile">The XACML policy file</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/></param>
        /// <returns>ActionResult describing the result of the operation</returns>
        [HttpPost("{id}/policy")]
        [HttpPut("{id}/policy")]
        [Authorize(Policy = AuthzConstants.POLICY_SCOPE_RESOURCEREGISTRY_WRITE)]
        [Produces("application/json")]
        public async Task<ActionResult> WritePolicy(string id, IFormFile policyFile, CancellationToken cancellationToken)
        {
            if (policyFile == null)
            {
                return BadRequest("The policy file can not be null");
            }

            Stream fileStream = policyFile.OpenReadStream();
            if (fileStream == null)
            {
                return BadRequest("The file stream can not be null");
            }

            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest("Unknown resource");
            }

            ServiceResource resource = await _resourceRegistry.GetResource(id, null, cancellationToken);

            if (resource == null && id.StartsWith(ResourceConstants.APPLICATION_RESOURCE_PREFIX))
            {
                // Resolve the app directly from application storage rather than the cached resource list,
                // so policy can be written for an app that was just published.
                string[] parts = id.Split('_', 3);
                if (parts.Length == 3)
                {
                    resource = await _resourceRegistry.GetAppResource(parts[1], parts[2], cancellationToken);
                }
            }

            if (resource == null)
            {
                return BadRequest("Unknown resource");
            }

            if (!AuthorizationUtil.HasWriteAccess(resource.HasCompetentAuthority?.Organization, User))
            {
                return Forbid();
            }

            try
            {
                using var policyFileContent = await fileStream.ReadToSequenceAsync(cancellationToken);
                bool successfullyStored = await _resourceRegistry.StorePolicy(resource, policyFileContent.AsReadOnlySequence, cancellationToken);

                if (successfullyStored)
                {
                    return Created(id + "/policy", null);
                }
            }
            catch (ArgumentException ex)
            {
                _logger.LogError(ex.Message);
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex.ToString());
                return StatusCode(500);
            }

            return BadRequest("Something went wrong in the upload of file to storage");
        }

        /// <summary>
        /// Deletes a resource from the resource registry
        /// </summary>
        /// <param name="id">The resource identifier to delete</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/></param>
        [HttpDelete("{id}")]
        [Authorize(Policy = AuthzConstants.POLICY_SCOPE_RESOURCEREGISTRY_WRITE)]
        public async Task<ActionResult> Delete(string id, CancellationToken cancellationToken)
        {
            var env = _serviceDescriptor.Environment;
            if (!EnvironmentAllowsDeletingOfResources(env))
            {
                _logger.LogInformation("Delete operation is not allowed in environment {Environment}", env);

                var result = Content($"Delete operation is not allowed in {env} environment");
                result.StatusCode = StatusCodes.Status403Forbidden;

                return result;
            }

            ServiceResource serviceResource = await _resourceRegistry.GetResource(id, null, cancellationToken);

            if (serviceResource == null)
            {
                return NotFound();
            }

            string orgClaim = User.GetOrgNumber();
            if (orgClaim != null)
            {
                if (!AuthorizationUtil.HasWriteAccess(serviceResource.HasCompetentAuthority?.Organization, User))
                {
                    return Forbid();
                }
            }

            await _resourceRegistry.Delete(id, cancellationToken);
            return NoContent();

            static bool EnvironmentAllowsDeletingOfResources(AltinnEnvironment env)
            {
                if (env.IsLocalDev || env.IsAT || env.IsYT || env.IsTT)
                {
                    return true;
                }

                if (env.ToString() == "TEST")
                {
                    return true;
                }

                return false;
            }
        }

        /// <summary>
        /// Allows for searching for resources in the resource registry
        /// </summary>
        /// <param name="search">The search model defining the search filter criterias</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/></param>
        /// <returns>A list of service resources found to match the search criterias</returns>
        [HttpGet("Search")]
        [Produces("application/json")]
        public async Task<List<ServiceResource>> Search([FromQuery] ResourceSearch search, CancellationToken cancellationToken)
        {
            return await _resourceRegistry.GetSearchResults(search, cancellationToken);
        }

        /// <summary>
        /// Gets the updated resources since the provided last updated time (inclusive)
        /// </summary>
        /// <param name="since">Date time used for filtering</param>
        /// <param name="token">Opaque continuation token containing ResourceUrn,SubjectUrn pair to skip past on rows matching "since" exactly</param>
        /// <param name="limit">Maximum number of pairs returned (1-1000, default: 1000)</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/></param>
        /// <returns>A list of updated subject/resource pairs since provided timestamp (inclusive)</returns>
        [HttpGet("updated", Name = "updated")]
        [Produces("application/json")]
        public async Task<ActionResult<Paginated<UpdatedResourceSubject>>> UpdatedResourceSubjects([FromQuery] DateTimeOffset since, [FromQuery(Name = "token")] Opaque<UpdatedResourceSubjectsContinuationToken> token = null, [FromQuery] int limit = 1000, CancellationToken cancellationToken = default)
        {
            if (limit is < 1 or > 1000)
            {
                return new AltinnValidationProblemDetails([
                    ValidationErrors.UpdatedResourceSubjects_InvalidLimit.ToValidationError(),
                ]).ToActionResult();
            }

            (Uri ResourceUrn, Uri SubjectUrn)? skipPastPair = null;

            if (token is not null)
            {
                skipPastPair = (token.Value.ResourceUrn, token.Value.SubjectUrn);
            }

            // Use maxItems + 1 in order to determine if there are more items to fetch
            List<UpdatedResourceSubject> updatedResourceSubjects = await _resourceRegistry.FindUpdatedResourceSubjects(since.ToUniversalTime(), limit + 1, skipPastPair, cancellationToken);

            if (updatedResourceSubjects.Count != limit + 1)
            {
                return Paginated.Create(updatedResourceSubjects, null);
            }

            updatedResourceSubjects.RemoveAt(limit);
            UpdatedResourceSubject last = updatedResourceSubjects[^1];

            string nextUrl = Url.Link("updated", new
            {
                since = last.UpdatedAt.ToString("O"),
                token = Opaque.Create(new UpdatedResourceSubjectsContinuationToken(last.ResourceUrn, last.SubjectUrn)),
                limit
            });

            return Paginated.Create(updatedResourceSubjects, nextUrl);
        }

        /// <summary>
        /// Gets a paginated feed of resources that have changed, ordered by change. Only resources that have
        /// had a policy uploaded at least once (the policy may be empty) are included, and each resource
        /// appears at most once, at the position of its latest change. A change is any create or update of
        /// the resource metadata or an update of the resource policy.
        /// Every page with items has a next-link, also the last one; an empty page without a next-link means
        /// the consumer has caught up and should poll again later with the next-link it already has.
        /// </summary>
        /// <param name="token">Opaque continuation token from the previous page's next-link. Omit to start from the beginning</param>
        /// <param name="limit">Maximum number of resources returned (1-1000, default: 1000)</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/></param>
        /// <returns>A paginated list of changed resources</returns>
        [HttpGet("changes", Name = "changes")]
        [Produces("application/json")]
        public async Task<ActionResult<Paginated<ResourceChange>>> ResourceChanges([FromQuery(Name = "token")] Opaque<long> token = null, [FromQuery] int limit = 1000, CancellationToken cancellationToken = default)
        {
            const int MinLimit = 1;
            const int MaxLimit = 1000;

            ValidationProblemBuilder errors = default;
            if (limit is < MinLimit or > MaxLimit)
            {
                errors.Add(ValidationErrors.ValueOutsideRange, "/$QUERY/limit", $"Limit must be between {MinLimit} and {MaxLimit}, was {limit}.");
            }

            if (errors.TryToActionResult(out var errorResult))
            {
                return errorResult;
            }

            long skipPastChangeId = token?.Value ?? 0;

            List<ResourceChange> changedResources = await _resourceRegistry.FindChangedResources(skipPastChangeId, limit, cancellationToken);

            // The feed is followed over time, so every non-empty page links to the position after its
            // last item, also when no more changes exist yet. Only an empty page has no next link: the
            // consumer has caught up and keeps the token it already has.
            if (changedResources.Count == 0)
            {
                return Paginated.Create(changedResources, null);
            }

            ResourceChange last = changedResources[^1];

            string nextUrl = Url.Link("changes", new
            {
                token = Opaque.Create(last.ChangeId),
                limit
            });

            return Paginated.Create(changedResources, nextUrl);
        }

        /// <summary>
        /// Checks that the resource owner owns the prefixes of the Maskinporten scopes on the resource.
        /// </summary>
        /// <returns>An error result, or <c>null</c> if the scopes are allowed</returns>
        private async Task<ActionResult> CheckScopePrefixes(ServiceResource serviceResource, CancellationToken cancellationToken)
        {
            List<string> scopes = MaskinportenSchemaAuthorizer.GetMaskinportenScopesFromServiceResource(serviceResource);
            if (scopes is not { Count: > 0 })
            {
                return null;
            }

            if (!await _featureManager.IsEnabledAsync(FeatureFlags.ValidateScopePrefixWithMaskinportenApi))
            {
                // Legacy check against the caller's token claims, skipped for the admin scope. Removed in #4341.
                return MaskinportenSchemaAuthorizer.IsAuthorizedForChangeResourceWithScopes(scopes, HttpContext.User, out List<string> forbiddenScopes)
                    ? null
                    : Unauthorized(MaskinportenSchemaAuthorizer.CreateErrorResponseMissingPrefix(forbiddenScopes));
            }

            IReadOnlyList<string> unownedScopes;
            try
            {
                unownedScopes = await _scopePrefixValidator.GetUnownedScopes(serviceResource.HasCompetentAuthority?.Organization, scopes, cancellationToken);
            }
            catch (ScopePrefixDataUnavailableException ex)
            {
                string safeResourceIdentifier = (serviceResource.Identifier ?? string.Empty)
                    .Replace("\r", string.Empty)
                    .Replace("\n", string.Empty);

                _logger.LogError(ex, "Could not validate Maskinporten scope prefixes for resource {ResourceId}", safeResourceIdentifier);
                return Problems.ScopePrefixList_Unavailable.ToActionResult();
            }

            return unownedScopes.Count == 0
                ? null
                : ValidationProblem(MaskinportenSchemaAuthorizer.CreateErrorResponseInvalidPrefix(unownedScopes));
        }

        private async Task<string> GetServiceOwnerOrgCode(ServiceResource serviceResource, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(serviceResource.HasCompetentAuthority?.Organization))
            {
                return null;
            }

            if (!Core.Register.OrganizationNumber.TryParse(serviceResource.HasCompetentAuthority.Organization, null, out var org))
            {
                return null;
            }

            ServiceOwnerLookup serviceOwners = await _serviceOwnerService.GetServiceOwners(cancellationToken);
            return serviceOwners.TryFind(org, out var owners) && owners.Length > 0 ? owners[0].OrgCode : null;
        }

        private static void TrimOrganizationNumber(ServiceResource serviceResource)
        {
            if (serviceResource.HasCompetentAuthority is { Organization: not null } competentAuthority)
            {
                competentAuthority.Organization = competentAuthority.Organization.Trim();
            }
        }
    }

    /// <summary>
    /// Continuation token for updated resource subjects. Used with "since" value to serve
    /// as tiebreaker when paginating over resource subjects having the same "updatedAt" value
    /// split across pages
    /// </summary>
    /// <param name="ResourceUrn">The resourceUrn.</param>
    /// <param name="SubjectUrn">The subjectUrn.</param>
    public record UpdatedResourceSubjectsContinuationToken(Uri ResourceUrn, Uri SubjectUrn);
}
