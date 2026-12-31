using Altinn.AccessManagement.Core.Enums;
using Altinn.AccessManagement.Core.Models;
using Altinn.AccessManagement.Core.Repositories.Interfaces;
using Altinn.AccessManagement.Enums;
using Altinn.AccessManagement.Persistence;
using Altinn.AccessMgmt.PersistenceEF.Audit;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Contexts;
using Altinn.AccessMgmt.PersistenceEF.Extensions;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Microsoft.EntityFrameworkCore;
using ResourceRegistryResourceType = Altinn.AccessManagement.Core.Models.ResourceRegistry.ResourceType;

namespace Altinn.AccessMgmt.Core.Services.Legacy;

/// <inheritdoc/>
public class DelegationMetadataEF(IAuditAccessor AuditAccessor, AppDbContext DbContext) : IDelegationMetadataRepository
{
    private string ConvertFromAppResourceId(string resourceId)
    {
        // TODO: Verify
        //// app_skd_skattemelding => skd/skattemelding
        return resourceId.Replace("app_", string.Empty).Replace('_', '/');
    }

    private string CheckAndConvertIfAppResourceId(string delegationChangeResourceId)
    {
        var resourceParts = delegationChangeResourceId.Split("/");
        if (resourceParts.Length == 2)
        {
            return $"app_{resourceParts[0]}_{resourceParts[1]}";
        }

        return delegationChangeResourceId;
    }

    private DelegationChange Convert(AssignmentResource assignmentResource)
    {
        return new DelegationChange()
        {
            DelegationChangeId = assignmentResource.Resource.Type.Name == "AltinnApp" || assignmentResource.Resource.Type.Name == "MigratedApp"
                ? assignmentResource.DelegationChangeId
                : 0,
            ResourceRegistryDelegationChangeId = assignmentResource.Resource.Type.Name != "AltinnApp" && assignmentResource.Resource.Type.Name != "MigratedApp"
                ? assignmentResource.DelegationChangeId
                : 0,
            Created = assignmentResource.Audit_ValidFrom.UtcDateTime,

            ResourceId = assignmentResource.Resource.Type.Name == "AltinnApp" || assignmentResource.Resource.Type.Name == "MigratedApp"
                ? ConvertFromAppResourceId(assignmentResource.Resource.RefId)
                : assignmentResource.Resource.RefId,

            ResourceType = assignmentResource.Resource.Type.Name,
            BlobStoragePolicyPath = assignmentResource.PolicyPath,
            BlobStorageVersionId = assignmentResource.PolicyVersion,

            FromUuid = assignmentResource.Assignment.FromId,
            FromUuidType = ConvertEntityTypeToUuidType(assignmentResource.Assignment.From.TypeId),
            OfferedByPartyId = assignmentResource.Assignment.From.PartyId.Value,

            PerformedByUuid = assignmentResource.Audit_ChangedBy.ToString(),
            PerformedByPartyId = assignmentResource.ChangedBy.PartyId,
            PerformedByUserId = assignmentResource.ChangedBy.UserId,
            PerformedByUuidType = ConvertEntityTypeToUuidType(assignmentResource.ChangedBy.TypeId),

            DelegationChangeType = DelegationChangeType.Grant,

            ToUuid = assignmentResource.Assignment.ToId,
            ToUuidType = ConvertEntityTypeToUuidType(assignmentResource.Assignment.To.TypeId),
            CoveredByUserId = assignmentResource.Assignment.To.UserId,
            CoveredByPartyId = assignmentResource.Assignment.To.UserId.HasValue ? null : assignmentResource.Assignment.To.PartyId, // If CoveredByUserId already has value skip setting CoveredByPartyId as old logic expects only one of these
        };
    }

    private DelegationChange ConvertForAuthorizedParties(AssignmentResource assignmentResource)
    {
        return new DelegationChange()
        {
            DelegationChangeId = assignmentResource.Resource.Type.Name == "AltinnApp" || assignmentResource.Resource.Type.Name == "MigratedApp"
                ? assignmentResource.DelegationChangeId
                : 0,
            ResourceRegistryDelegationChangeId = assignmentResource.Resource.Type.Name != "AltinnApp" && assignmentResource.Resource.Type.Name != "MigratedApp"
                ? assignmentResource.DelegationChangeId
                : 0,
            Created = assignmentResource.Audit_ValidFrom.UtcDateTime,

            ResourceId = assignmentResource.Resource.RefId,

            ResourceType = assignmentResource.Resource.Type.Name,
            BlobStoragePolicyPath = assignmentResource.PolicyPath,
            BlobStorageVersionId = assignmentResource.PolicyVersion,

            FromUuid = assignmentResource.Assignment.FromId,
            FromUuidType = ConvertEntityTypeToUuidType(assignmentResource.Assignment.From.TypeId),
            OfferedByPartyId = assignmentResource.Assignment.From.PartyId.Value,

            PerformedByUuid = assignmentResource.Audit_ChangedBy.ToString(),
            PerformedByPartyId = assignmentResource.ChangedBy.PartyId,
            PerformedByUserId = assignmentResource.ChangedBy.UserId,
            PerformedByUuidType = ConvertEntityTypeToUuidType(assignmentResource.ChangedBy.TypeId),

            DelegationChangeType = DelegationChangeType.Grant,

            ToUuid = assignmentResource.Assignment.ToId,
            ToUuidType = ConvertEntityTypeToUuidType(assignmentResource.Assignment.To.TypeId),
            CoveredByUserId = assignmentResource.Assignment.To.UserId,
            CoveredByPartyId = assignmentResource.Assignment.To.UserId.HasValue ? null : assignmentResource.Assignment.To.PartyId, // If CoveredByUserId already has value skip setting CoveredByPartyId as old logic expects only one of these
        };
    }

    private InstanceDelegationChange Convert(AssignmentInstance assignmentInstance)
    {
        return new InstanceDelegationChange()
        {
            ToUuidType = ConvertEntityTypeToUuidType(assignmentInstance.Assignment.To.TypeId),
            ToUuid = assignmentInstance.Assignment.ToId,

            PerformedBy = assignmentInstance.Audit_ChangedBy.ToString(),
            PerformedByType = UuidType.NotSpecified,

            FromUuid = assignmentInstance.Assignment.FromId,
            FromUuidType = ConvertEntityTypeToUuidType(assignmentInstance.Assignment.From.TypeId),

            BlobStoragePolicyPath = assignmentInstance.PolicyPath,
            BlobStorageVersionId = assignmentInstance.PolicyVersion,

            ResourceId = assignmentInstance.Resource.RefId,
            InstanceId = assignmentInstance.InstanceId,

            InstanceDelegationMode = InstanceDelegationMode.ParallelSigning,
            InstanceDelegationChangeId = assignmentInstance.DelegationChangeId,

            Created = assignmentInstance.Audit_ValidFrom.UtcDateTime,
        };
    }

    private UuidType ConvertEntityTypeToUuidType(Guid entityTypeId)
    {
        /*
        Missing map for:
            - UuidType.Resource
            - UuidType.Party
        */

        if (entityTypeId.Equals(EntityTypeConstants.Person))
        {
            return UuidType.Person;
        }

        if (entityTypeId.Equals(EntityTypeConstants.Organization))
        {
            return UuidType.Organization;
        }

        if (entityTypeId.Equals(EntityTypeConstants.SystemUser))
        {
            return UuidType.SystemUser;
        }

        if (entityTypeId.Equals(EntityTypeConstants.EnterpriseUser))
        {
            return UuidType.EnterpriseUser;
        }

        return UuidType.NotSpecified;
    }

    private async Task<DelegationChange> GetAssignmentResource(Guid id)
    {
        return Convert(await DbContext.AssignmentResources
            .AsNoTracking()
            .Include(t => t.Assignment).ThenInclude(t => t.From)
            .Include(t => t.Assignment).ThenInclude(t => t.To)
            .Include(t => t.Resource).ThenInclude(t => t.Type)
            .Include(t => t.Resource).ThenInclude(t => t.Provider)
            .Include(t => t.ChangedBy)
            .SingleAsync(t => t.Id == id)
            );
    }

    private async Task<InstanceDelegationChange> GetAssignmentInstance(Guid id)
    {
        return Convert(await DbContext.AssignmentInstances
            .AsNoTracking()
            .Include(t => t.Assignment).ThenInclude(t => t.From)
            .Include(t => t.Assignment).ThenInclude(t => t.To)
            .Include(t => t.Resource).ThenInclude(t => t.Type)
            .Include(t => t.Resource).ThenInclude(t => t.Provider)
            .SingleAsync(t => t.Id == id)
            );
    }

    private async Task<Resource> GetResource(string resourceIdentifier, CancellationToken cancellationToken = default)
    {
        return await DbContext.Resources.AsNoTracking().Include(t => t.Type).FirstOrDefaultAsync(t => t.RefId == resourceIdentifier, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<DelegationChange>> GetAllCurrentAppDelegationChanges(
        List<int> offeredByPartyIds,
        List<string> altinnAppIds,
        List<int> coveredByPartyIds = null,
        List<int> coveredByUserIds = null,
        CancellationToken cancellationToken = default
        )
    {
        if (offeredByPartyIds?.Count < 1)
        {
            throw new ArgumentNullException(nameof(offeredByPartyIds));
        }

        if (altinnAppIds?.Count < 1)
        {
            throw new ArgumentNullException(nameof(altinnAppIds));
        }

        if (coveredByPartyIds == null && coveredByUserIds == null)
        {
            throw new ArgumentException($"Both params: {nameof(coveredByUserIds)}, {nameof(coveredByPartyIds)} cannot be null.");
        }

        var resourceRefIds = altinnAppIds.Select(CheckAndConvertIfAppResourceId);

        var result = await DbContext.AssignmentResources.AsNoTracking()
            .Include(t => t.Assignment).ThenInclude(t => t.From)
            .Include(t => t.Assignment).ThenInclude(t => t.To)
            .Include(t => t.Resource).ThenInclude(t => t.Type)
            .Include(t => t.ChangedBy)
            .Where(t => resourceRefIds.Contains(t.Resource.RefId))
            .Where(t => t.Assignment.From.PartyId.HasValue && offeredByPartyIds.Contains(t.Assignment.From.PartyId.Value))
            .WhereIf(coveredByPartyIds != null && coveredByPartyIds.Any(), t => t.Assignment.To.PartyId.HasValue && coveredByPartyIds.Contains(t.Assignment.To.PartyId.Value))
            .WhereIf(coveredByUserIds != null && coveredByUserIds.Any(), t => t.Assignment.To.UserId.HasValue && coveredByUserIds.Contains(t.Assignment.To.UserId.Value))
            .ToListAsync(cancellationToken);

        return result.Select(Convert).ToList();
    }

    /// <inheritdoc/>
    public async Task<List<DelegationChange>> GetAllCurrentAppDelegationChanges(
        List<string> altinnAppIds,
        List<int> fromPartyIds,
        UuidType toUuidType,
        Guid toUuid,
        CancellationToken cancellationToken = default
        )
    {
        if (altinnAppIds?.Count < 1)
        {
            throw new ArgumentNullException(nameof(altinnAppIds));
        }

        if (fromPartyIds?.Count < 1)
        {
            throw new ArgumentNullException(nameof(fromPartyIds));
        }

        if (toUuidType == UuidType.NotSpecified)
        {
            throw new ArgumentException($"Param: {nameof(toUuidType)} must be specified.");
        }

        if (toUuid == Guid.Empty)
        {
            throw new ArgumentException($"Param: {nameof(toUuid)} must be specified.");
        }

        var resourceRefIds = altinnAppIds.Select(CheckAndConvertIfAppResourceId);

        var result = await DbContext.AssignmentResources.AsNoTracking()
            .Include(t => t.Assignment).ThenInclude(t => t.From)
            .Include(t => t.Assignment).ThenInclude(t => t.To)
            .Include(t => t.Resource).ThenInclude(t => t.Type)
            .Include(t => t.ChangedBy)
            .Where(t => resourceRefIds.Contains(t.Resource.RefId))
            .Where(t => t.Assignment.From.PartyId.HasValue && fromPartyIds.Contains(t.Assignment.From.PartyId.Value))
            .Where(t => t.Assignment.ToId == toUuid)
            .ToListAsync(cancellationToken);

        return result.Select(Convert).ToList();
    }

    /// <inheritdoc/>
    public async Task<DelegationChange> GetCurrentDelegationChange(ResourceAttributeMatchType resourceMatchType, string resourceId, int offeredByPartyId, int? coveredByPartyId, int? coveredByUserId, Guid? toUuid, UuidType toUuidType, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(resourceId))
        {
            throw new ArgumentException($"Param: {nameof(resourceId)} cannot be null or whitespace.");
        }

        if (offeredByPartyId == 0)
        {
            throw new ArgumentException($"Param: {nameof(offeredByPartyId)} cannot be zero.");
        }

        if (coveredByPartyId == null && coveredByUserId == null && toUuidType != UuidType.SystemUser)
        {
            throw new ArgumentException($"All params: {nameof(coveredByUserId)}, {nameof(coveredByPartyId)}, {nameof(toUuid)} cannot be null.");
        }

        var from = await DbContext.Entities.AsNoTracking().FirstOrDefaultAsync(t => t.PartyId == offeredByPartyId, cancellationToken);

        if (from == null)
        {
            throw new KeyNotFoundException($"OfferedBy not found with partyId '{offeredByPartyId}'");
        }

        var result = await DbContext.AssignmentResources.AsNoTracking()
            .Include(t => t.Assignment).ThenInclude(t => t.To)
            .Include(t => t.Assignment).ThenInclude(t => t.From)
            .Include(t => t.Resource).ThenInclude(t => t.Type)
            .Include(t => t.ChangedBy)
            .Where(t => t.Resource.RefId == CheckAndConvertIfAppResourceId(resourceId))
            .Where(t => t.Assignment.FromId == from.Id)
            .WhereIf(coveredByPartyId != null, t => t.Assignment.To.PartyId == coveredByPartyId)
            .WhereIf(coveredByUserId != null, t => t.Assignment.To.UserId == coveredByUserId)
            .WhereIf(toUuid.HasValue, t => t.Assignment.ToId == toUuid.Value)
            .SingleOrDefaultAsync(cancellationToken);

        return result == null
            ? null
            : Convert(result);
    }

    /// <inheritdoc/>
    public async Task<DelegationChange> InsertDelegation(ResourceAttributeMatchType resourceMatchType, DelegationChange delegationChange, CancellationToken cancellationToken = default)
    {
        delegationChange.DelegationChangeId = delegationChange.DelegationChangeId == 0 ? 1 : delegationChange.DelegationChangeId;

        if (AuditAccessor.AuditValues.ChangedBySystem == SystemEntityConstants.Altinn2AddRulesApi)
        {
            var performedByValid = Guid.TryParse(delegationChange.PerformedByUuid, out var performedById);
            var changedBy = performedByValid ? performedById : AuditAccessor.AuditValues.ChangedBy;
            var validFrom = delegationChange.Created.HasValue ? delegationChange.Created.Value : AuditAccessor.AuditValues.ValidFrom;
            var operationId = AuditAccessor.AuditValues.OperationId;

            AuditAccessor.AuditValues = new AuditValues(changedBy, SystemEntityConstants.Altinn2AddRulesApi, operationId, validFrom);
        }

        var resource = await DbContext.Resources.AsNoTracking().Include(t => t.Type).SingleAsync(t => t.RefId == CheckAndConvertIfAppResourceId(delegationChange.ResourceId), cancellationToken);
        bool removeAssignmentIfLastMaskinportenSchema = false;

        var role = RoleConstants.Rightholder;
        if (resource.Type.Name == "MaskinportenSchema")
        {
            role = RoleConstants.Supplier;
            removeAssignmentIfLastMaskinportenSchema = true;
        }

        var from = delegationChange.FromUuid.HasValue
            ? await DbContext.Entities.AsNoTracking().SingleAsync(t => t.Id == delegationChange.FromUuid.Value, cancellationToken)
            : await DbContext.Entities.AsNoTracking().SingleAsync(t => t.PartyId == delegationChange.OfferedByPartyId, cancellationToken);
        var to = delegationChange.ToUuid.HasValue
            ? await DbContext.Entities.AsNoTracking().SingleAsync(t => t.Id == delegationChange.ToUuid.Value, cancellationToken)
            : delegationChange.CoveredByUserId.HasValue
                ? await DbContext.Entities.AsNoTracking().SingleAsync(t => t.UserId == delegationChange.CoveredByUserId, cancellationToken)
                : await DbContext.Entities.AsNoTracking().SingleAsync(t => t.PartyId == delegationChange.CoveredByPartyId, cancellationToken);

        var assignment = await DbContext.Assignments.FirstOrDefaultAsync(t => t.FromId == from.Id && t.ToId == to.Id && t.RoleId == role.Id, cancellationToken);
        AssignmentResource assignmentResource = null;

        if (assignment == null)
        {
            if (delegationChange.DelegationChangeType == DelegationChangeType.RevokeLast)
            {
                return null;
            }

            assignment = new Assignment()
            {
                Id = Guid.CreateVersion7(),
                FromId = from.Id,
                ToId = to.Id,
                RoleId = role.Id
            };
            DbContext.Assignments.Add(assignment);
            await DbContext.SaveChangesAsync(cancellationToken);
        }
        else
        {
            assignmentResource = await DbContext.AssignmentResources.FirstOrDefaultAsync(t => t.AssignmentId == assignment.Id && t.ResourceId == resource.Id, cancellationToken);
        }

        if (assignmentResource == null)
        {
            if (delegationChange.DelegationChangeType != DelegationChangeType.RevokeLast)
            {
                assignmentResource = new AssignmentResource()
                {
                    Id = Guid.CreateVersion7(),
                    AssignmentId = assignment.Id,
                    ResourceId = resource.Id,
                    PolicyPath = delegationChange.BlobStoragePolicyPath,
                    PolicyVersion = delegationChange.BlobStorageVersionId,
                    DelegationChangeId = delegationChange.DelegationChangeId,
                };
                DbContext.AssignmentResources.Add(assignmentResource);
                await DbContext.SaveChangesAsync(cancellationToken);

                return await GetAssignmentResource(assignmentResource.Id);
            }

            return null;

            /*
            // If we want audit log
            else
            {
                assignmentResource = new AssignmentResource()
                {
                    Id = Guid.CreateVersion7(),
                    AssignmentId = assignment.Id,
                    ResourceId = resource.Id,
                    PolicyPath = delegationChange.BlobStoragePolicyPath,
                    PolicyVersion = delegationChange.BlobStorageVersionId,
                    DelegationChangeId = delegationChange.DelegationChangeId,
                };
                DbContext.AssignmentResources.Add(assignmentResource);
                await DbContext.SaveChangesAsync(cancellationToken);

                DbContext.AssignmentResources.Remove(assignmentResource);
                await DbContext.SaveChangesAsync(cancellationToken);
            }
            */
        }
        else
        {
            if (delegationChange.DelegationChangeType == DelegationChangeType.RevokeLast)
            {
                /*
                // If we want audit log
                assignmentResource.PolicyPath = delegationChange.BlobStoragePolicyPath;
                assignmentResource.PolicyVersion = delegationChange.BlobStorageVersionId;
                assignmentResource.DelegationChangeId = delegationChange.DelegationChangeId;
                await DbContext.SaveChangesAsync(cancellationToken);
                */

                DbContext.AssignmentResources.Remove(assignmentResource);
                await DbContext.SaveChangesAsync(cancellationToken);

                if (removeAssignmentIfLastMaskinportenSchema)
                {
                    bool removeAssignment = await CheckCascadingAssignmentRevoke(assignment.Id, cancellationToken);
                    if (removeAssignment)
                    {
                        DbContext.Assignments.Remove(assignment);
                        await DbContext.SaveChangesAsync(cancellationToken);
                    }
                }

                return null;
            }
            else
            {
                assignmentResource.PolicyPath = delegationChange.BlobStoragePolicyPath;
                assignmentResource.PolicyVersion = delegationChange.BlobStorageVersionId;
                assignmentResource.DelegationChangeId = delegationChange.DelegationChangeId;

                await DbContext.SaveChangesAsync(cancellationToken);

                return await GetAssignmentResource(assignmentResource.Id);
            }
        }
    }

    /// <summary>
    ///  Fetches all instance delegated to given param
    /// </summary>
    /// <param name="toUuid">list of parties that has received an instance delegation</param>
    /// <param name="cancellationToken">cancellation token</param>
    /// <returns></returns>
    public async Task<List<InstanceDelegationChange>> GetAllCurrentReceivedInstanceDelegations(List<Guid> toUuid, CancellationToken cancellationToken = default)
    {
        var result = await DbContext.AssignmentInstances.AsNoTracking()
          .Include(t => t.Assignment).ThenInclude(t => t.From)
          .Include(t => t.Assignment).ThenInclude(t => t.To)
          .Include(t => t.Resource).ThenInclude(t => t.Type)
          .Where(t => toUuid.Contains(t.Assignment.ToId))
          .ToListAsync(cancellationToken);

        return result.Select(Convert).ToList();
    }

    /// <inheritdoc />
    public async Task<InstanceDelegationChange> GetLastInstanceDelegationChange(InstanceDelegationChangeRequest request, CancellationToken cancellationToken = default)
    {
        var result = await DbContext.AssignmentInstances.AsNoTracking()
            .Include(t => t.Assignment).ThenInclude(t => t.From)
            .Include(t => t.Assignment).ThenInclude(t => t.To)
            .Include(t => t.Resource).ThenInclude(t => t.Type)

            .Where(t => t.Resource.RefId == request.Resource)
            .Where(t => t.InstanceId == request.Instance)
            .Where(t => t.Assignment.FromId == request.FromUuid)
            .Where(t => t.Assignment.ToId == request.ToUuid)
            .SingleOrDefaultAsync(cancellationToken);

        if (result == null)
        {
            return null;
        }

        return Convert(result);
    }

    /// <inheritdoc />
    public async Task<InstanceDelegationChange> InsertInstanceDelegation(InstanceDelegationChange instanceDelegationChange, CancellationToken cancellationToken = default)
    {
        instanceDelegationChange.InstanceDelegationChangeId = instanceDelegationChange.InstanceDelegationChangeId == 0 ? 1 : instanceDelegationChange.InstanceDelegationChangeId;

        if (AuditAccessor.AuditValues.ChangedBySystem == SystemEntityConstants.Altinn2AddRulesApi)
        {
            var performedByValid = Guid.TryParse(instanceDelegationChange.PerformedBy, out var performedById);
            var changedBy = performedByValid ? performedById : AuditAccessor.AuditValues.ChangedBy;
            var validFrom = instanceDelegationChange.Created.HasValue ? instanceDelegationChange.Created.Value : AuditAccessor.AuditValues.ValidFrom;
            var operationId = AuditAccessor.AuditValues.OperationId;

            AuditAccessor.AuditValues = new AuditValues(changedBy, SystemEntityConstants.Altinn2AddRulesApi, operationId, validFrom);
        }

        var role = instanceDelegationChange.InstanceDelegationSource == InstanceDelegationSource.App
            ? RoleConstants.AppControlledRightholder
            : RoleConstants.Rightholder;
        var from = await DbContext.Entities.AsNoTracking().SingleAsync(t => t.Id == instanceDelegationChange.FromUuid, cancellationToken);
        var to = await DbContext.Entities.AsNoTracking().SingleAsync(t => t.Id == instanceDelegationChange.ToUuid, cancellationToken);
        var resource = await DbContext.Resources.AsNoTracking().SingleAsync(t => t.RefId == instanceDelegationChange.ResourceId, cancellationToken);

        var assignment = await DbContext.Assignments.FirstOrDefaultAsync(t => t.FromId == from.Id && t.ToId == to.Id && t.RoleId == role.Id, cancellationToken);
        if (assignment == null)
        {
            if (instanceDelegationChange.DelegationChangeType == DelegationChangeType.RevokeLast)
            {
                return null;
            }

            assignment = new Assignment()
            {
                Id = Guid.CreateVersion7(),
                FromId = from.Id,
                ToId = to.Id,
                RoleId = role.Id
            };
            DbContext.Assignments.Add(assignment);
            await DbContext.SaveChangesAsync(cancellationToken);
        }

        var assignmentInstance = await DbContext.AssignmentInstances.FirstOrDefaultAsync(t => t.AssignmentId == assignment.Id && t.ResourceId == resource.Id && t.InstanceId == instanceDelegationChange.InstanceId, cancellationToken);
        bool isRevokelast = false;
        InstanceDelegationChange dummyResultForRevokeLast = null;

        if (assignmentInstance == null)
        {
            if (instanceDelegationChange.DelegationChangeType == DelegationChangeType.RevokeLast)
            {
                // Nothing to revoke — the assignment instance never existed.
                return null;
            }

            assignmentInstance = new AssignmentInstance()
            {
                Id = Guid.CreateVersion7(),
                AssignmentId = assignment.Id,
                ResourceId = resource.Id,
                InstanceId = instanceDelegationChange.InstanceId,
                PolicyPath = instanceDelegationChange.BlobStoragePolicyPath,
                PolicyVersion = instanceDelegationChange.BlobStorageVersionId,
                DelegationChangeId = instanceDelegationChange.InstanceDelegationChangeId,
            };
            DbContext.AssignmentInstances.Add(assignmentInstance);
        }
        else
        {
            if (instanceDelegationChange.DelegationChangeType == DelegationChangeType.RevokeLast)
            {
                dummyResultForRevokeLast = await GetAssignmentInstance(assignmentInstance.Id);
                DbContext.AssignmentInstances.Remove(assignmentInstance);
                isRevokelast = true;
            }
            else
            {
                assignmentInstance.PolicyPath = instanceDelegationChange.BlobStoragePolicyPath;
                assignmentInstance.PolicyVersion = instanceDelegationChange.BlobStorageVersionId;
                assignmentInstance.DelegationChangeId = instanceDelegationChange.InstanceDelegationChangeId;
            }
        }

        await DbContext.SaveChangesAsync(cancellationToken);

        if (isRevokelast)
        {
            bool removeAssignment = await CheckCascadingAssignmentRevoke(assignment.Id, cancellationToken);

            if (removeAssignment)
            {
                DbContext.Assignments.Remove(assignment);
                await DbContext.SaveChangesAsync(cancellationToken);
            }

            return dummyResultForRevokeLast; // Must emulate that a 'revoke last' row still exists, as it no longer exists after revoke last is performed.
        }

        return await GetAssignmentInstance(assignmentInstance.Id);
    }

    /// <summary>
    /// Check if all connections to the assignment is removed
    /// 
    /// WARNING:    If this method is missing checks it can lead to cascading revokes of assignments and data loss that was not 
    ///             intended so this has to be updated toghether with any new feature that adds dependencies on assignments
    ///             
    /// There exist a similar test in Altinn.AccessMgmt.Core.Services.AssignmentService.CheckCascadingAssignmentRevoke that 
    /// must be kept in sync if new connections are added.
    /// </summary>
    /// <param name="assignmentId">The assignment to check for connections</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/></param>
    /// <returns>true if there is no remaining connections, false if there exist at least one remaining connection</returns>
    private async Task<bool> CheckCascadingAssignmentRevoke(Guid assignmentId, CancellationToken cancellationToken)
    {
        var packages = await DbContext.AssignmentPackages.AsNoTracking()
                    .Where(t => t.AssignmentId == assignmentId)
                    .ToListAsync(cancellationToken);
        if (packages != null && packages.Any())
        {
            return false;
        }

        var resources = await DbContext.AssignmentResources.AsNoTracking()
            .Where(t => t.AssignmentId == assignmentId)
            .ToListAsync(cancellationToken);
        if (resources != null && resources.Any())
        {
            return false;
        }

        var instances = await DbContext.AssignmentInstances.AsNoTracking()
            .Where(t => t.AssignmentId == assignmentId)
            .ToListAsync(cancellationToken);
        if (instances != null && instances.Any())
        {
            return false;
        }

        var delegationsFromAssingment = await DbContext.Delegations.AsNoTracking()
            .Where(t => t.FromId == assignmentId)
            .ToListAsync(cancellationToken);
        if (delegationsFromAssingment != null && delegationsFromAssingment.Any())
        {
            return false;
        }

        var delegationsToAssignment = await DbContext.Delegations.AsNoTracking()
            .Where(t => t.ToId == assignmentId)
            .ToListAsync(cancellationToken);
        if (delegationsToAssignment != null && delegationsToAssignment.Any())
        {
            return false;
        }

        return true;
    }

    /// <inheritdoc />
    public async Task<bool> InsertMultipleInstanceDelegations(List<PolicyWriteOutput> policyWriteOutputs, CancellationToken cancellationToken = default)
    {
        try
        {
            HashSet<Assignment> assignmentsToCheckForConnections = [];
            foreach (var policy in policyWriteOutputs)
            {
                var resource = await GetResource(policy.Rules.ResourceId, cancellationToken);

                var role = policy.Rules.InstanceDelegationSource == InstanceDelegationSource.App
                    ? RoleConstants.AppControlledRightholder
                    : RoleConstants.Rightholder;

                var assignment = await DbContext.Assignments.FirstOrDefaultAsync(t => t.FromId == policy.Rules.FromUuid && t.ToId == policy.Rules.ToUuid && t.RoleId == role.Id, cancellationToken);

                if (assignment == null || resource == null)
                {
                    // Removes the assignment already processed before aborting the processing
                    foreach (Assignment currentAssignment in assignmentsToCheckForConnections)
                    {
                        bool removeAssignment = await CheckCascadingAssignmentRevoke(currentAssignment.Id, cancellationToken);

                        if (removeAssignment)
                        {
                            DbContext.Assignments.Remove(currentAssignment);
                        }
                    }

                    await DbContext.SaveChangesAsync(cancellationToken);

                    throw new KeyNotFoundException("Assignment or resource not found for given policy");
                }

                var assignmentInstance = await DbContext.AssignmentInstances.FirstOrDefaultAsync(t => t.AssignmentId == assignment.Id && t.ResourceId == resource.Id && t.InstanceId == policy.Rules.InstanceId, cancellationToken);

                if (assignmentInstance is null)
                {
                    assignmentInstance = new AssignmentInstance()
                    {
                        Id = Guid.CreateVersion7(),
                        AssignmentId = assignment.Id,
                        ResourceId = resource.Id,
                        InstanceId = policy.Rules.InstanceId,
                        DelegationChangeId = 0,
                        PolicyPath = policy.PolicyPath,
                        PolicyVersion = policy.VersionId,
                    };

                    DbContext.AssignmentInstances.Add(assignmentInstance);
                }

                if (policy.ChangeType == DelegationChangeType.RevokeLast)
                {
                    DbContext.AssignmentInstances.Remove(assignmentInstance);
                    assignmentsToCheckForConnections.Add(assignment);
                }
            }

            await DbContext.SaveChangesAsync(cancellationToken);

            foreach (Assignment assignment in assignmentsToCheckForConnections)
            {
                bool removeAssignment = await CheckCascadingAssignmentRevoke(assignment.Id, cancellationToken);

                if (removeAssignment)
                {
                    DbContext.Assignments.Remove(assignment);
                }
            }

            await DbContext.SaveChangesAsync(cancellationToken);

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<List<InstanceDelegationChange>> GetAllLatestInstanceDelegationChanges(InstanceDelegationSource source, string resourceID, string instanceID, CancellationToken cancellationToken = default)
    {
        // Currently only to be used for fetching app controlled instance delegations.
        var result = await DbContext.AssignmentInstances.AsNoTracking()
           .Include(t => t.Assignment).ThenInclude(t => t.From)
           .Include(t => t.Assignment).ThenInclude(t => t.To)
           .Include(t => t.Resource).ThenInclude(t => t.Type)
           .Where(t => t.Resource.RefId == resourceID)
           .Where(t => t.InstanceId.EndsWith(instanceID))
           .Where(t => t.Assignment.RoleId == (source == InstanceDelegationSource.App ? RoleConstants.AppControlledRightholder.Id : RoleConstants.Rightholder.Id))
           .ToListAsync(cancellationToken);

        return result.Select(Convert).ToList();
    }

    /// <inheritdoc />
    public async Task<IEnumerable<InstanceDelegationChange>> GetActiveInstanceDelegations(List<string> resourceIds, Guid from, List<Guid> to, List<Guid> toAppControlledRightholders, CancellationToken cancellationToken = default)
    {
        HashSet<AssignmentInstance> result = [];

        if (to is { Count: > 0 })
        {
            result.UnionWith(await DbContext.AssignmentInstances.AsNoTracking()
                .Include(t => t.Assignment).ThenInclude(t => t.From)
                .Include(t => t.Assignment).ThenInclude(t => t.To)
                .Include(t => t.Resource).ThenInclude(t => t.Type)
                .Where(t => t.Assignment.FromId == from)
                .Where(t => resourceIds.Contains(t.Resource.RefId))
                .Where(t => to.Contains(t.Assignment.ToId))
                .ToListAsync(cancellationToken));
        }

        if (toAppControlledRightholders != null && toAppControlledRightholders.Any())
        {
            result.UnionWith(await DbContext.AssignmentInstances.AsNoTracking()
               .Include(t => t.Assignment).ThenInclude(t => t.From)
               .Include(t => t.Assignment).ThenInclude(t => t.To)
               .Include(t => t.Resource).ThenInclude(t => t.Type)
               .Where(t => t.Assignment.FromId == from)
               .Where(t => t.Assignment.RoleId == RoleConstants.AppControlledRightholder.Id)
               .Where(t => resourceIds.Contains(t.Resource.RefId))
               .Where(t => t.InstanceSourceTypeId == InstanceSourceTypeConstants.AltinnApp.Id)
               .Where(t => toAppControlledRightholders.Contains(t.Assignment.ToId))
               .ToListAsync(cancellationToken));
        }

        return result.Select(Convert).ToList();
    }

    /// <inheritdoc/>
    public async Task<List<DelegationChange>> GetAllCurrentResourceRegistryDelegationChanges(List<int> offeredByPartyIds, List<string> resourceRegistryIds, List<int> coveredByPartyIds = null, int? coveredByUserId = null, CancellationToken cancellationToken = default)
    {
        if (offeredByPartyIds?.Count == 0)
        {
            throw new ArgumentNullException(nameof(offeredByPartyIds));
        }

        List<DelegationChange> delegationChanges = new List<DelegationChange>();
        var resourceRefIds = resourceRegistryIds.Select(CheckAndConvertIfAppResourceId).ToList();

        if (coveredByPartyIds?.Count > 0)
        {
            delegationChanges.AddRange(await GetReceivedResourceRegistryDelegationsForCoveredByPartys(coveredByPartyIds, offeredByPartyIds, resourceRefIds, cancellationToken: cancellationToken));
        }

        if (coveredByUserId.HasValue)
        {
            delegationChanges.AddRange(await GetReceivedResourceRegistryDelegationsForCoveredByUser(coveredByUserId.Value, offeredByPartyIds, resourceRefIds, cancellationToken: cancellationToken));
        }

        return delegationChanges;
    }

    /// <inheritdoc/>
    public async Task<List<DelegationChange>> GetAllCurrentResourceRegistryDelegationChanges(List<string> resourceRegistryIds, List<int> fromPartyIds, UuidType toUuidType, Guid toUuid, CancellationToken cancellationToken = default)
    {
        return await GetAllCurrentAppDelegationChanges(
            altinnAppIds: resourceRegistryIds,
            fromPartyIds: fromPartyIds,
            toUuidType: toUuidType,
            toUuid: toUuid,
            cancellationToken: cancellationToken
            );
    }

    /// <inheritdoc/>
    public async Task<List<DelegationChange>> GetOfferedResourceRegistryDelegations(int offeredByPartyId, List<string> resourceRegistryIds = null, List<ResourceRegistryResourceType> resourceTypes = null, CancellationToken cancellationToken = default)
    {
        var resourceTypeNames = resourceTypes?.Select(MapResourceTypeToResourceTypeName).ToList();
        var resourceRefIds = resourceRegistryIds?.Select(CheckAndConvertIfAppResourceId);
        var result = await DbContext.AssignmentResources.AsNoTracking()
           .Include(t => t.Assignment).ThenInclude(t => t.From)
           .Include(t => t.Assignment).ThenInclude(t => t.To)
           .Include(t => t.Resource).ThenInclude(t => t.Type)
           .Include(t => t.ChangedBy)
           .Where(t => t.Assignment.From.PartyId.HasValue && t.Assignment.From.PartyId.Value == offeredByPartyId)
           .WhereIf(resourceRefIds != null && resourceRefIds.Any(), t => resourceRefIds.Contains(t.Resource.RefId))
           .WhereIf(resourceTypes != null && resourceTypes.Any(), t => resourceTypeNames.Contains(t.Resource.Type.Name))
           .ToListAsync(cancellationToken);

        return result.Select(Convert).ToList();
    }

    /// <inheritdoc/>
    public async Task<List<DelegationChange>> GetReceivedResourceRegistryDelegationsForCoveredByPartys(List<int> coveredByPartyIds, List<int> offeredByPartyIds = null, List<string> resourceRegistryIds = null, List<ResourceRegistryResourceType> resourceTypes = null, CancellationToken cancellationToken = default)
    {
        var resourceTypeNames = resourceTypes?.Select(MapResourceTypeToResourceTypeName).ToList();
        var resourceRefIds = resourceRegistryIds?.Select(CheckAndConvertIfAppResourceId);
        var result = await DbContext.AssignmentResources.AsNoTracking()
           .Include(t => t.Assignment).ThenInclude(t => t.From)
           .Include(t => t.Assignment).ThenInclude(t => t.To)
           .Include(t => t.Resource).ThenInclude(t => t.Type)
           .Include(t => t.ChangedBy)
           .Where(t => t.Assignment.To.PartyId.HasValue && coveredByPartyIds.Contains(t.Assignment.To.PartyId.Value))
           .WhereIf(resourceRefIds != null && resourceRefIds.Any(), t => resourceRefIds.Contains(t.Resource.RefId))
           .WhereIf(offeredByPartyIds != null && offeredByPartyIds.Any(), t => t.Assignment.From.PartyId.HasValue && offeredByPartyIds.Contains(t.Assignment.From.PartyId.Value))
           .WhereIf(resourceTypes != null && resourceTypes.Any(), t => resourceTypeNames.Contains(t.Resource.Type.Name))
           .ToListAsync(cancellationToken);

        return result.Select(Convert).ToList();
    }

    /// <inheritdoc/>
    public async Task<List<DelegationChange>> GetReceivedResourceRegistryDelegationsForCoveredByUser(int coveredByUserId, List<int> offeredByPartyIds, List<string> resourceRegistryIds = null, List<ResourceRegistryResourceType> resourceTypes = null, CancellationToken cancellationToken = default)
    {
        var resourceTypeNames = resourceTypes?.Select(MapResourceTypeToResourceTypeName).ToList();
        var resourceRefIds = resourceRegistryIds?.Select(CheckAndConvertIfAppResourceId);
        var result = await DbContext.AssignmentResources.AsNoTracking()
           .Include(t => t.Assignment).ThenInclude(t => t.From)
           .Include(t => t.Assignment).ThenInclude(t => t.To)
           .Include(t => t.Resource).ThenInclude(t => t.Type)
           .Include(t => t.ChangedBy)
           .Where(t => t.Assignment.To.UserId.HasValue && t.Assignment.To.UserId.Value == coveredByUserId)
           .Where(t => t.Assignment.From.PartyId.HasValue && offeredByPartyIds.Contains(t.Assignment.From.PartyId.Value))
           .WhereIf(resourceRefIds != null && resourceRefIds.Any(), t => resourceRefIds.Contains(t.Resource.RefId))
           .WhereIf(resourceTypes != null && resourceTypes.Any(), t => resourceTypeNames.Contains(t.Resource.Type.Name))
           .ToListAsync(cancellationToken);

        return result.Select(Convert).ToList();
    }

    /// <inheritdoc/>
    public async Task<List<DelegationChange>> GetResourceRegistryDelegationChanges(List<string> resourceIds, int offeredByPartyId, int coveredByPartyId, ResourceRegistryResourceType resourceType, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException("This method is no longer implemented.");
    }

    /// <inheritdoc/>
    public async Task<List<DelegationChange>> GetResourceRegistryDelegationChanges(List<string> resourceIds, Guid? offeredByPartyUuid, Guid? coveredByPartyUuid, ResourceRegistryResourceType resourceType, CancellationToken cancellationToken = default)
    {
        var resourceRefIds = resourceIds.Select(CheckAndConvertIfAppResourceId);

        var resourceKeys = await DbContext.Resources.AsNoTracking()
            .Where(t => resourceRefIds.Contains(t.RefId))
            .Select(t => new
            {
                t.Id,
                t.RefId
            })
            .ToListAsync(cancellationToken);

        var assignmentResources = await DbContext.AssignmentResources.AsNoTracking()
           .WhereIf(offeredByPartyUuid.HasValue, t => t.Assignment.FromId == offeredByPartyUuid)
           .WhereIf(coveredByPartyUuid.HasValue, t => t.Assignment.ToId == coveredByPartyUuid)
           .Where(t => resourceKeys.Select(r => r.Id).Contains(t.ResourceId))
           .Select(t => new DelegationChange
           {
               ToUuid = t.Assignment.ToId,
               FromUuid = t.Assignment.FromId,
               Created = t.Audit_ValidFrom.UtcDateTime,
               ResourceId = t.ResourceId.ToString(),
           })
           .ToListAsync(cancellationToken);

        foreach (var assignmentResource in assignmentResources)
        {
            assignmentResource.ResourceId = resourceKeys.Find(r => r.Id == Guid.Parse(assignmentResource.ResourceId)).RefId;
        }

        return assignmentResources;
    }

    /// <inheritdoc/>
    public async Task<List<DelegationChange>> GetOfferedDelegations(List<int> offeredByPartyIds, CancellationToken cancellationToken = default)
    {
        var result = await DbContext.AssignmentResources.AsNoTracking()
           .Include(t => t.Assignment).ThenInclude(t => t.From)
           .Include(t => t.Assignment).ThenInclude(t => t.To)
           .Include(t => t.Resource).ThenInclude(t => t.Type)
           .Include(t => t.ChangedBy)
           .Where(t => t.Assignment.From.PartyId.HasValue && offeredByPartyIds.Contains(t.Assignment.From.PartyId.Value))
           .Where(t => t.Assignment.RoleId == RoleConstants.Rightholder)
           .ToListAsync(cancellationToken);

        return result.Select(Convert).ToList();
    }

    /// <inheritdoc/>
    public async Task<List<DelegationChange>> GetAllDelegationChangesForAuthorizedParties(List<int> coveredByUserIds, List<int> coveredByPartyIds, CancellationToken cancellationToken = default)
    {
        var partyChanges = DbContext.AssignmentResources.AsNoTracking()
          .Include(t => t.Assignment).ThenInclude(t => t.From)
          .Include(t => t.Assignment).ThenInclude(t => t.To)
          .Include(t => t.Resource).ThenInclude(t => t.Type)
          .Include(t => t.ChangedBy)
          .Where(t => t.Assignment.To.PartyId.HasValue && coveredByPartyIds.Contains(t.Assignment.To.PartyId.Value))
          .Where(t => t.Assignment.RoleId == RoleConstants.Rightholder);

        var userChanges = DbContext.AssignmentResources.AsNoTracking()
          .Include(t => t.Assignment).ThenInclude(t => t.From)
          .Include(t => t.Assignment).ThenInclude(t => t.To)
          .Include(t => t.Resource).ThenInclude(t => t.Type)
          .Include(t => t.ChangedBy)
          .Where(t => t.Assignment.To.UserId.HasValue && coveredByUserIds.Contains(t.Assignment.To.UserId.Value))
          .Where(t => t.Assignment.RoleId == RoleConstants.Rightholder);

        var result = await partyChanges.Union(userChanges).ToListAsync(cancellationToken);

        return result.Select(Convert).ToList();
    }

    /// <inheritdoc/>
    public async Task<List<DelegationChange>> GetAllDelegationChangesForAuthorizedParties(List<Guid> toPartyUuids, CancellationToken cancellationToken = default)
    {
        var result = await DbContext.AssignmentResources.AsNoTracking()
          .Include(t => t.Assignment).ThenInclude(t => t.From)
          .Include(t => t.Assignment).ThenInclude(t => t.To)
          .Include(t => t.Resource).ThenInclude(t => t.Type)
          .Include(t => t.ChangedBy)
          .Where(t => toPartyUuids.Contains(t.Assignment.ToId))
          .Where(t => t.Assignment.RoleId == RoleConstants.Rightholder)
          .ToListAsync(cancellationToken);

        return result.Select(ConvertForAuthorizedParties).ToList();
    }

    private static string MapResourceTypeToResourceTypeName(ResourceRegistryResourceType resourceType)
    {
        return resourceType switch
        {
            ResourceRegistryResourceType.AltinnApp => "AltinnApp",
            ResourceRegistryResourceType.MaskinportenSchema => "MaskinportenSchema",
            ResourceRegistryResourceType.Systemresource => "SystemResource",
            ResourceRegistryResourceType.GenericAccessResource => "GenericAccessResource",
            ResourceRegistryResourceType.Altinn2Service => "Altinn2Service",
            ResourceRegistryResourceType.BrokerService => "BrokerService",
            ResourceRegistryResourceType.CorrespondenceService => "CorrespondenceService",
            ResourceRegistryResourceType.Consent => "Consent",
            ResourceRegistryResourceType.MigratedApp => "MigratedApp",
            _ => throw new ArgumentOutOfRangeException(nameof(resourceType), $"Not expected resource type value: {resourceType}"),
        };
    }
}
