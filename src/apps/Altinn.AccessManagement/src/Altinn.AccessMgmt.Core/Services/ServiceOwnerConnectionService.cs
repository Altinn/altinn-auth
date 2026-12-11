using System.Diagnostics;
using Altinn.AccessManagement.Core.Clients.Interfaces;
using Altinn.AccessManagement.Core.Errors;
using Altinn.AccessManagement.Core.Models;
using Altinn.AccessManagement.Core.Models.AccessList;
using Altinn.AccessManagement.Core.Services.Interfaces;
using Altinn.AccessMgmt.Core.Services.Contracts;
using Altinn.AccessMgmt.Core.Utils;
using Altinn.AccessMgmt.Core.Utils.Helper;
using Altinn.AccessMgmt.Core.Validation;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Contexts;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.Authorization.Api.Contracts.AccessManagement;
using Altinn.Authorization.Api.Contracts.Authorization;
using Altinn.Authorization.Api.Contracts.Register;
using Altinn.Authorization.Api.Contracts.ResourceRegistry;
using Altinn.Authorization.ProblemDetails;
using Microsoft.EntityFrameworkCore;

namespace Altinn.AccessMgmt.Core.Services
{
    public class ServiceOwnerConnectionService(
        AppDbContext dbContext,
        IConnectionService connectionService,
        IContextRetrievalService contextRetrievalService,
        ISingleRightsService singleRightsService,
        IAccessListsAuthorizationClient accessListsAuthorizationClient) : IServiceOwnerConnectionService
    {
        /// <inheritdoc />
        public async Task<Result<AssignmentPackageDto>> AddPackage(Guid fromId, Guid toId, Guid packageId, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
        {
            if (fromId == toId)
            {
                return Problems.SelfDelegationNotAllowed;
            }

            var options = new ConnectionOptions(configureConnection);

            // Validate From / To entity types against the configured options.
            var (fromEntity, toEntity) = await ConnectionWriteValidation.GetFromAndToEntitiesAsync(dbContext, fromId, toId, cancellationToken);
            var problem = ConnectionWriteValidation.ValidateWriteOpInput(fromEntity, toEntity, options);
            if (problem is not null)
            {
                return problem;
            }

            // Look for existing direct rightholder assignment
            Assignment? assignment = await dbContext.Assignments
                .Where(a => a.FromId == fromId)
                .Where(a => a.ToId == toId)
                .Where(a => a.RoleId == RoleConstants.Rightholder)
                .FirstOrDefaultAsync(cancellationToken);

            if (assignment == null)
            {
                assignment = new Assignment()
                {
                    FromId = fromId,
                    ToId = toId,
                    RoleId = RoleConstants.Rightholder
                };

                await dbContext.Assignments.AddAsync(assignment, cancellationToken);
            }

            // Check if package already assigned
            AssignmentPackage? existingAssignmentPackage = await dbContext.AssignmentPackages
                .AsNoTracking()
                .Where(a => a.AssignmentId == assignment.Id)
                .Where(a => a.PackageId == packageId)
                .FirstOrDefaultAsync(cancellationToken);

            if (existingAssignmentPackage is { })
            {
                return DtoMapper.Convert(existingAssignmentPackage);
            }

            var newAssignmentPackage = new AssignmentPackage()
            {
                AssignmentId = assignment.Id,
                PackageId = packageId,
            };

            await dbContext.AssignmentPackages.AddAsync(newAssignmentPackage, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            return DtoMapper.Convert(newAssignmentPackage);
        }

        /// <inheritdoc />>
        public async Task<Result<bool>> RevokePackage(Guid fromId, Guid toId, Guid packageId, Guid autenticatedServiceOwnerId, CancellationToken cancellationToken = default)
        {
            // Look for existing direct rightholder assignment
            Assignment? assignment = await dbContext.Assignments
                .Where(a => a.FromId == fromId)
                .Where(a => a.ToId == toId)
                .Where(a => a.RoleId == RoleConstants.Rightholder)
                .FirstOrDefaultAsync(cancellationToken);

            // Return if no assignment exsists
            if (assignment == null)
            {
                return false;
            }

            // Fetch assigned package
            AssignmentPackage? assignmentPackage = await dbContext.AssignmentPackages
                .AsNoTracking()
                .Where(a => a.AssignmentId == assignment.Id)
                .Where(a => a.PackageId == packageId)
                .FirstOrDefaultAsync(cancellationToken);

            // Return if no assignment package exsists
            if (assignmentPackage == null)
            {
                return false;
            }

            // Check if assignment package is delegated by authorized entity
            if (assignmentPackage.Audit_ChangedBy != autenticatedServiceOwnerId)
            {
                return Problems.PackageNotRevocableFromAssignment;
            }

            // If the revoked package is InnbyggerSkatteforholdPrivatpersoner, we need to check if there is an existing
            // PrivateTaxAffairs assignment delegated by the serviceowner that also needs to be revoked.
            if (packageId == PackageConstants.InnbyggerSkatteforholdPrivatpersoner.Id)
            {
                // Look for existing direct PrivateTaxAffairs assignment delegated by the serviceowner
                Assignment? skatteforholdRole = await dbContext.Assignments
                    .Where(a => a.FromId == fromId)
                    .Where(a => a.ToId == toId)
                    .Where(a => a.RoleId == RoleConstants.PrivateTaxAffairs)
                    .Where(a => a.Audit_ChangedBy == autenticatedServiceOwnerId)
                    .FirstOrDefaultAsync(cancellationToken);

                if (skatteforholdRole is not null)
                {
                    // Revoke PrivateTaxAffairs assignment
                    dbContext.Assignments.Remove(skatteforholdRole);
                }
            }

            // Revoke assignment package
            dbContext.AssignmentPackages.Remove(assignmentPackage);
            await dbContext.SaveChangesAsync(cancellationToken);

            // Remove assignment if we now deleted the last connection to the assignment.
            await RemoveAssignment(assignment, cancellationToken);

            return true;
        }

        /// <inheritdoc />
        public async Task<Result<AssignmentResourceDto>> AddResource(Guid fromId, Guid toId, Resource resource, IEnumerable<string> rightKeys, Guid authenticatedServiceOwnerId, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
        {
            if (resource is null)
            {
                return Problems.InvalidResource;
            }

            // MaskinportenSchema resources are delegated through the maskinporten delegation API, not as rightholder resources.
            if (string.Equals(resource.Type?.Name, "MaskinportenSchema", StringComparison.OrdinalIgnoreCase))
            {
                return Problems.ResourceNotDelegable;
            }

            List<string> keys = rightKeys?
                .Where(key => !string.IsNullOrWhiteSpace(key))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? [];

            if (keys.Count == 0)
            {
                return Problems.MissingRightKey;
            }

            if (fromId == toId)
            {
                return Problems.SelfDelegationNotAllowed;
            }

            var options = new ConnectionOptions(configureConnection);

            // Validate From / To entity types against the configured options.
            var (fromEntity, toEntity) = await ConnectionWriteValidation.GetFromAndToEntitiesAsync(dbContext, fromId, toId, cancellationToken);
            var problem = ConnectionWriteValidation.ValidateWriteOpInput(fromEntity, toEntity, options);
            if (problem is not null)
            {
                return problem;
            }

            // ValidateWriteOpInput returns a problem when either entity is missing.
            Debug.Assert(fromEntity is not null);

            Entity? serviceOwner = await dbContext.Entities
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == authenticatedServiceOwnerId, cancellationToken);

            if (serviceOwner is null)
            {
                return Problems.PartyNotFound;
            }

            // The Delegable flag, imported from the resource registry, decides whether the resource may be delegated at all.
            // The service owner ConnectionsController checks this first, to answer before ownership and with a detail;
            // this guard is defence in depth, so the service does not depend on its caller for it.
            if (!resource.Delegable)
            {
                return Problems.ResourceNotDelegable;
            }

            // Validate that all requested right keys exist in the resource policy
            List<RightDto> availableRights = await contextRetrievalService.GetResourcePolicyV2(resource.RefId, cancellationToken: cancellationToken);
            if (availableRights is null)
            {
                return Problems.MissingMetadata;
            }

            if (keys.Any(key => !availableRights.Any(right => string.Equals(right.Key, key, StringComparison.OrdinalIgnoreCase))))
            {
                return Problems.InvalidRightKey;
            }

            // A resource in access list mode can only be used by organizations on one of its access lists. A delegation
            // from an organization on none of them would be stored but give the recipient nothing, so refuse it.
            if (DelegationCheckHelper.IsAccessListModeEnabledAndApplicable(resource.AccessListMode, fromEntity.TypeId))
            {
                foreach (string key in keys)
                {
                    // The same right the policy writer picks for the key (SingleRightsService.GenerateRules).
                    RightDto right = availableRights.First(right => right.Key.Equals(key, StringComparison.InvariantCultureIgnoreCase));
                    if (!await IsOnAccessList(fromEntity.Id, resource.RefId, right, cancellationToken))
                    {
                        return Problems.FromPartyNotOnAccessList;
                    }
                }
            }

            // Look for existing direct rightholder assignment
            Assignment? assignment = await dbContext.Assignments
                .Where(a => a.FromId == fromId)
                .Where(a => a.ToId == toId)
                .Where(a => a.RoleId == RoleConstants.Rightholder)
                .FirstOrDefaultAsync(cancellationToken);

            if (assignment is not null)
            {
                // A service owner may only add to or change a resource delegation it wrote itself. Once anyone
                // else has touched the delegation, that decision takes priority over the service owner.
                AssignmentResource? existingResource = await dbContext.AssignmentResources
                    .AsNoTracking()
                    .Where(a => a.AssignmentId == assignment.Id)
                    .Where(a => a.ResourceId == resource.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (existingResource is not null && existingResource.Audit_ChangedBy != authenticatedServiceOwnerId)
                {
                    return Problems.ResourceDelegationChangedByOther;
                }
            }

            bool assignmentCreated = false;
            if (assignment == null)
            {
                assignment = new Assignment()
                {
                    FromId = fromId,
                    ToId = toId,
                    RoleId = RoleConstants.Rightholder
                };

                await dbContext.Assignments.AddAsync(assignment, cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
                assignmentCreated = true;
            }

            // Write the delegation policy. The policy administration point stores the assignment resource for the rightholder assignment.
            List<Rule> rules = await singleRightsService.TryWriteDelegationPolicyRules(fromEntity, toEntity, resource, keys, serviceOwner, ignoreExistingPolicy: false, cancellationToken: cancellationToken);
            if (rules.Count == 0 || !rules.All(rule => rule.CreatedSuccessfully))
            {
                if (assignmentCreated)
                {
                    dbContext.Assignments.Remove(assignment);
                    await dbContext.SaveChangesAsync(cancellationToken);
                }

                return Problems.DelegationPolicyRuleWriteFailed;
            }

            AssignmentResource? assignmentResource = await dbContext.AssignmentResources
                .AsNoTracking()
                .Where(a => a.AssignmentId == assignment.Id)
                .Where(a => a.ResourceId == resource.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (assignmentResource is null)
            {
                return Problems.DelegationPolicyRuleWriteFailed;
            }

            return DtoMapper.Convert(assignmentResource);
        }

        /// <inheritdoc />
        public async Task<Result<bool>> RevokeResource(Guid fromId, Guid toId, Guid resourceId, Guid authenticatedServiceOwnerId, CancellationToken cancellationToken = default)
        {
            // Look for existing direct rightholder assignment
            Assignment? assignment = await dbContext.Assignments
                .Where(a => a.FromId == fromId)
                .Where(a => a.ToId == toId)
                .Where(a => a.RoleId == RoleConstants.Rightholder)
                .FirstOrDefaultAsync(cancellationToken);

            // Return if no assignment exists
            if (assignment == null)
            {
                return false;
            }

            // Fetch assigned resource
            AssignmentResource? assignmentResource = await dbContext.AssignmentResources
                .Where(a => a.AssignmentId == assignment.Id)
                .Where(a => a.ResourceId == resourceId)
                .FirstOrDefaultAsync(cancellationToken);

            // Return if no assignment resource exists
            if (assignmentResource == null)
            {
                return false;
            }

            // Check if assignment resource is delegated by authorized entity
            if (assignmentResource.Audit_ChangedBy != authenticatedServiceOwnerId)
            {
                return Problems.ResourceNotRevocableFromAssignment;
            }

            // Clear the delegation policy before removing the assignment resource
            await singleRightsService.ClearPolicyRules(assignmentResource.PolicyPath, assignmentResource.PolicyVersion, cancellationToken);

            dbContext.AssignmentResources.Remove(assignmentResource);
            await dbContext.SaveChangesAsync(cancellationToken);

            // Remove the assignment if it was created by the service owner and we now deleted the last connection to it.
            if (assignment.Audit_ChangedBy == authenticatedServiceOwnerId)
            {
                await RemoveAssignment(assignment, cancellationToken);
            }

            return true;
        }

        /// <inheritdoc />
        public async Task<Result<List<RightDto>>> GetResourceRights(string resource, string languageCode = "nb", CancellationToken cancellationToken = default)
        {
            // The same Delegable guard as in AddResource, so the lookup does not advertise rights the add endpoint refuses to delegate.
            // The service owner ConnectionsController checks this first, to answer before ownership and with a detail;
            // this guard is defence in depth, so the service does not depend on its caller for it.
            bool? delegable = await dbContext.Resources
                .AsNoTracking()
                .Where(r => r.RefId == resource)
                .Select(r => (bool?)r.Delegable)
                .FirstOrDefaultAsync(cancellationToken);

            if (delegable is null)
            {
                return Problems.InvalidResource;
            }

            if (!delegable.Value)
            {
                return Problems.ResourceNotDelegable;
            }

            List<RightDto> rights = await contextRetrievalService.GetResourcePolicyV2(resource, languageCode, cancellationToken);
            if (rights is null)
            {
                return Problems.MissingMetadata;
            }

            return rights;
        }

        private async Task<bool> IsOnAccessList(Guid partyUuid, string resource, RightDto right, CancellationToken cancellationToken)
        {
            if (right.Action is null)
            {
                return false;
            }

            AccessListAuthorizationRequest request = new()
            {
                Subject = PartyUrn.PartyUuid.Create(partyUuid),
                Resource = ResourceIdUrn.ResourceId.Create(ResourceIdentifier.CreateUnchecked(resource)),
                Action = ActionUrn.ActionId.Create(ActionIdentifier.CreateUnchecked(right.Action.Value)),
            };

            AccessListAuthorizationResponse response = await accessListsAuthorizationClient.AuthorizePartyForAccessList(request, cancellationToken);
            return response?.Result == AccessListAuthorizationResult.Authorized;
        }

        private async Task<ValidationProblemInstance?> RemoveAssignment(Assignment assignment, CancellationToken cancellationToken = default)
        {
            // Altinn 2 role assignments between the same parties are deliberately not passed in as connected references.
            // They only block a removal that cascades, and a revoke made by a service owner never cascades.
            var problem = await connectionService.CheckAssignmentForConnectedReferences(assignment, cancellationToken: cancellationToken);

            if (problem is { })
            {
                return problem;
            }

            dbContext.Remove(assignment);
            await dbContext.SaveChangesAsync(cancellationToken);

            return null;
        }
    }
}
