using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using Altinn.AccessManagement.Core.Clients.Interfaces;
using Altinn.AccessManagement.Core.Errors;
using Altinn.AccessManagement.Core.Models;
using Altinn.AccessManagement.Core.Models.AccessList;
using Altinn.AccessManagement.Core.Models.Party;
using Altinn.AccessManagement.Core.Models.ResourceRegistry;
using Altinn.AccessManagement.Core.Services.Interfaces;
using Altinn.AccessMgmt.Core.Appsettings;
using Altinn.AccessMgmt.Core.Constants.Translation;
using Altinn.AccessMgmt.Core.Extensions;
using Altinn.AccessMgmt.Core.Notifications;
using Altinn.AccessMgmt.Core.Services.Contracts;
using Altinn.AccessMgmt.Core.Utils;
using Altinn.AccessMgmt.Core.Utils.Helper;
using Altinn.AccessMgmt.Core.Validation;
using Altinn.AccessMgmt.Persistence.Services.Models;
using Altinn.AccessMgmt.PersistenceEF.Audit;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Contexts;
using Altinn.AccessMgmt.PersistenceEF.Extensions;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.AccessMgmt.PersistenceEF.Queries;
using Altinn.AccessMgmt.PersistenceEF.Queries.Connection;
using Altinn.AccessMgmt.PersistenceEF.Queries.Connection.Models;
using Altinn.AccessMgmt.PersistenceEF.Utils;
using Altinn.Authorization.ABAC.Xacml;
using Altinn.Authorization.Api.Contracts.AccessManagement;
using Altinn.Authorization.Api.Contracts.AccessManagement.Enums;
using Altinn.Authorization.Api.Contracts.Authorization;
using Altinn.Authorization.Api.Contracts.Register;
using Altinn.Authorization.Api.Contracts.ResourceRegistry;
using Altinn.Authorization.Api.Contracts.ResourceRegistry.Enums;
using Altinn.Authorization.ProblemDetails;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using Npgsql;

namespace Altinn.AccessMgmt.Core.Services;

/// <inheritdoc />
public partial class ConnectionService(
    AppDbContext dbContext,
    ConnectionQuery connectionQuery,
    IAuditAccessor auditAccessor,
    IOptions<CoreAppsettings> appsettings,
    IAMPartyService partyService,
    IContextRetrievalService contextRetrievalService,
    IAccessListsAuthorizationClient accessListsAuthorizationClient,
    IPolicyRetrievalPoint policyRetrievalPoint,
    IRoleService roleService,
    ITranslationService translationService,
    ISingleRightsService singleRightsService,
    AppLifecycleFeatures lifecycleFeatures,
    IFeatureManager featureManager) : IConnectionService
{
    public async Task<Result<IEnumerable<ConnectionDto>>> Get(Guid party, Guid? fromId, Guid? toId, bool includeClientDelegations = true, bool includeAgentConnections = true, bool includeAccessPackages = false, bool includeResources = false, bool includeInstances = false, Action<ConnectionOptions>? configureConnections = null, string? languageCode = null, CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnections);
        var (from, to) = await GetFromAndToEntities(fromId, toId, cancellationToken);
        var problem = ValidateReadOpInput(fromId, from, toId, to, options);
        if (problem is { })
        {
            if (problem.ErrorCode == Problems.PartyNotFound.ErrorCode)
            {
                return new List<ConnectionDto>();
            }

            return problem;
        }

        var direction = party == fromId
            ? ConnectionQueryDirection.ToOthers
            : ConnectionQueryDirection.FromOthers;

        var connections = await connectionQuery.GetConnectionsAsync(
            new ConnectionQueryFilter()
            {
                FromIds = fromId.HasValue ? [fromId.Value] : null,
                ToIds = toId.HasValue ? [toId.Value] : null,
                EnrichEntities = true,
                IncludeSubConnections = true,
                IncludeKeyRole = true,
                IncludeMainUnitConnections = true,
                IncludeDelegation = includeClientDelegations,
                IncludeDelegationResources = includeClientDelegations,
                IncludePackages = includeAccessPackages,
                IncludeResources = includeResources,
                IncludeInstances = includeInstances,
                EnrichPackageResources = false,
                ExcludeDeleted = false,
                ExcludeRoleIds = includeAgentConnections ? null : [RoleConstants.Agent.Id]
            },
            direction,
            cancellationToken
        );

        var result = direction == ConnectionQueryDirection.FromOthers
            ? DtoMapper.ConvertFromOthers(connections, getSingle: fromId.HasValue)
            : DtoMapper.ConvertToOthers(connections, getSingle: toId.HasValue);

        await result
            .SelectMany(FlattenConnections)
            .SelectMany(c => c.Resources ?? [])
            .TranslateDistinctInPlaceAsync(translationService, languageCode);

        return result;
    }

    private static IEnumerable<ConnectionDto> FlattenConnections(ConnectionDto connection)
    {
        yield return connection;

        foreach (var sub in connection.Connections ?? [])
        {
            foreach (var nested in FlattenConnections(sub))
            {
                yield return nested;
            }
        }
    }

    /// <inheritdoc/>
    public async Task<Result<AssignmentDto>> AddRightholder(Guid fromId, Guid toId, Action<ConnectionOptions>? configureConnections = null, CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnections);
        var (from, to) = await GetFromAndToEntities(fromId, toId, cancellationToken);
        var problem = ValidateWriteOpInput(from, to, options);
        if (problem is { })
        {
            return problem;
        }

        Debug.Assert(from is not null);
        Debug.Assert(to is not null);

        var existingAssignment = await dbContext.Assignments
            .AsNoTracking()
            .Where(e => e.FromId == from.Id)
            .Where(e => e.ToId == to.Id)
            .Where(e => e.RoleId == RoleConstants.Rightholder)
            .FirstOrDefaultAsync(cancellationToken);

        if (existingAssignment is { })
        {
            return DtoMapper.Convert(existingAssignment);
        }

        var assignment = new Assignment()
        {
            FromId = fromId,
            ToId = toId,
            RoleId = RoleConstants.Rightholder,
        };

        await dbContext.Assignments.AddAsync(assignment, cancellationToken);
        await RightholderAddedNotification.Upsert(
            dbContext,
            from.Id,
            to.Id,
            appsettings?.Value?.Notifications?.RightholderAddedNotifyInSeconds ?? RightholderAddedNotification.DefaultNotifyInSeconds,
            cancellationToken
        );

        await dbContext.SaveChangesAsync(cancellationToken);

        return DtoMapper.Convert(assignment);
    }

    /// <inheritdoc />
    public async Task<ValidationProblemInstance?> CheckAssignmentForConnectedReferences(Assignment? assignment, List<Assignment>? a2Assignments = null, CancellationToken cancellationToken = default)
    {
        // WARNING! The list of connected entities to check for active connections must be in sync with the connections that are actually deleted in the cascade delete in the database,
        // otherwise we might end up deleting data that was not evaluted for cascading delete. Idealy this would have been only one method but given the problem returned is difrent from
        // that used in AssignmentService we need to duplicate the checks here, as it is already published and would be a breaking change.
        // Changes here must also be done in AssignmentService.CheckCascadingAssignmentRevoke(Guid assignmentId, CancellationToken cancellationToken).
        IEnumerable<AssignmentPackage>? assignedPackages = null;
        IEnumerable<AssignmentResource>? resources = null;
        IEnumerable<AssignmentInstance>? instances = null;
        IEnumerable<PersistenceEF.Models.Delegation>? delegationsFrom = null;
        IEnumerable<PersistenceEF.Models.Delegation>? delegationsTo = null;

        if (assignment is { })
        {
            assignedPackages = await dbContext.AssignmentPackages
                .AsNoTracking()
                .Where(p => p.AssignmentId == assignment.Id)
                .ToListAsync(cancellationToken);

            resources = await dbContext.AssignmentResources
                .AsNoTracking()
                .Where(p => p.AssignmentId == assignment.Id)
                .ToListAsync(cancellationToken);

            instances = await dbContext.AssignmentInstances
                .AsNoTracking()
                .Where(p => p.AssignmentId == assignment.Id)
                .ToListAsync(cancellationToken);

            delegationsFrom = await dbContext.Delegations
                .AsNoTracking()
                .Where(p => p.FromId == assignment.Id)
                .ToListAsync(cancellationToken);

            delegationsTo = await dbContext.Delegations
                .AsNoTracking()
                .Where(p => p.ToId == assignment.Id)
                .ToListAsync(cancellationToken);
        }

        var problem = ValidationComposer.Validate(
            AssignmentPackageValidation.HasAssignedPackages(assignedPackages),
            AssignmentResourceValidation.HasAssignedResources(resources),
            AssignmentInstanceValidation.HasAssignedInstances(instances),
            AssignmentA2RoleValidation.HasAssignedA2Roles(a2Assignments),
            DelegationValidation.HasDelegationsAssigned(delegationsFrom),
            DelegationValidation.HasDelegationsAssigned(delegationsTo)
        );

        return problem;
    }

    public async Task<ValidationProblemInstance?> RemoveAssignment(Guid fromId, Guid toId, bool cascade = false, Action<ConnectionOptions>? configureConnections = null, CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnections);
        var (from, to) = await GetFromAndToEntities(fromId, toId, cancellationToken);
        var problem = ValidateWriteOpInput(from, to, options);
        if (problem is { })
        {
            return problem;
        }

        var existingAssignment = await dbContext.Assignments
            .AsTracking()
            .Where(e => e.FromId == fromId)
            .Where(e => e.ToId == toId)
            .Where(e => e.RoleId == RoleConstants.Rightholder)
            .FirstOrDefaultAsync(cancellationToken);

        var a2Assignments = await dbContext.Assignments
            .AsTracking()
            .Include(e => e.Role)
            .Where(e => e.FromId == fromId)
            .Where(e => e.ToId == toId)
            .Where(e => e.Role.ProviderId == ProviderConstants.Altinn2.Id)
            .ToListAsync(cancellationToken);

        if (!cascade)
        {
            problem = await CheckAssignmentForConnectedReferences(existingAssignment, a2Assignments, cancellationToken);

            if (problem is { })
            {
                return problem;
            }
        }

        bool accessToBeDeleted = false;
        if (existingAssignment is { })
        {
            dbContext.Remove(existingAssignment);
            accessToBeDeleted = true;
        }

        if (a2Assignments.Count > 0)
        {
            dbContext.RemoveRange(a2Assignments);
            accessToBeDeleted = true;
        }

        if (accessToBeDeleted)
        {
            await RightholderRemovedNotification.Upsert(
                dbContext,
                fromId,
                toId,
                appsettings?.Value?.Notifications?.RightholderRemovedNotifyInSeconds ?? RightholderRemovedNotification.DefaultNotifyInSeconds,
                cancellationToken
            );

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return null;
    }

    #region Resources

    public async Task<Result<IEnumerable<ResourcePermissionDto>>> GetResources(Guid party, Guid? fromId, Guid? toId, Guid? resourceId, Action<ConnectionOptions>? configureConnections = null, string? languageCode = null, CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnections);
        var (from, to) = await GetFromAndToEntities(fromId, toId, cancellationToken);
        var problem = ValidateReadOpInput(fromId, from, toId, to, options);
        if (problem is { })
        {
            if (problem.ErrorCode == Problems.PartyNotFound.ErrorCode)
            {
                return new List<ResourcePermissionDto>();
            }

            return problem;
        }

        var direction = party == fromId
            ? ConnectionQueryDirection.ToOthers
            : ConnectionQueryDirection.FromOthers;

        var includeChangeInfo = await IsChangeInfoEnabled(cancellationToken);

        var resources = await connectionQuery.GetConnectionsAsync(
            new ConnectionQueryFilter()
            {
                ResourceIds = resourceId.HasValue ? [resourceId.Value] : null,
                FromIds = from != null ? [from.Id] : null,
                ToIds = to != null ? [to.Id] : null,
                IncludeResources = true,
                IncludeKeyRole = true,
                IncludeMainUnitConnections = true,
                IncludeSubConnections = true,
                IncludePackages = false,
                EnrichPackageResources = false,
                IncludeDelegation = true,
                IncludeDelegationResources = true,
                IncludeChangeInfo = includeChangeInfo,
            },
            direction,
            cancellationToken
        );

        var performers = await GetPerformers(resources, includeChangeInfo, cancellationToken);
        var result = DtoMapper.ConvertResources(resources, performers);
        await result.Select(r => r.Resource).TranslateDistinctInPlaceAsync(translationService, languageCode);

        return result;
    }

    public async Task<Result<IEnumerable<InstancePermissionDto>>> GetResourceInstances(Guid party, Guid? fromId, Guid? toId, Guid? resourceId, string instanceId, Action<ConnectionOptions>? configureConnections = null, string? languageCode = null, CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnections);
        var (from, to) = await GetFromAndToEntities(fromId, toId, cancellationToken);
        var problem = ValidateReadOpInput(fromId, from, toId, to, options);
        if (problem is { })
        {
            if (problem.ErrorCode == Problems.PartyNotFound.ErrorCode)
            {
                return new List<InstancePermissionDto>();
            }

            return problem;
        }

        var direction = party == fromId
            ? ConnectionQueryDirection.ToOthers
            : ConnectionQueryDirection.FromOthers;

        var includeChangeInfo = await IsChangeInfoEnabled(cancellationToken);

        var instances = await connectionQuery.GetConnectionsAsync(
            new ConnectionQueryFilter()
            {
                RoleIds = [RoleConstants.Rightholder.Id],
                ResourceIds = resourceId.HasValue ? [resourceId.Value] : null,
                InstanceIds = !string.IsNullOrEmpty(instanceId) ? [instanceId] : null,
                FromIds = from != null ? [from.Id] : null,
                ToIds = to != null ? [to.Id] : null,
                IncludeInstances = true,
                IncludeResources = false,
                IncludeKeyRole = true,
                IncludeMainUnitConnections = false,
                IncludeSubConnections = false,
                IncludePackages = false,
                EnrichPackageResources = false,
                IncludeDelegation = false,
                IncludeChangeInfo = includeChangeInfo,
            },
            direction,
            cancellationToken
        );

        var performers = await GetPerformers(instances, includeChangeInfo, cancellationToken);
        var result = MapConnectionsToInstancePermissions(instances, performers);
        await result.Select(r => r.Resource).TranslateDistinctInPlaceAsync(translationService, languageCode);

        return result;
    }

    /// <summary>
    /// Whether to read who last changed each access and when. Checked per request, so the extra load can be
    /// turned off at runtime with <see cref="AccessMgmtFeatureFlags.EnableEnduserConnectionsChangeInfo"/>.
    /// </summary>
    private Task<bool> IsChangeInfoEnabled(CancellationToken cancellationToken) =>
        featureManager.IsEnabledAsync(AccessMgmtFeatureFlags.EnableEnduserConnectionsChangeInfo, cancellationToken);

    /// <summary>
    /// Looks up everyone who last changed the packages, resources and instances on the connections, in one query.
    /// Used in both directions; <see cref="DtoMapper.ConvertAuditEntity"/> keeps personal identifiers out of the response.
    /// Returns <c>null</c> without walking the connections when change info is turned off, and makes no query when no change is recorded.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, Entity>?> GetPerformers(IEnumerable<ConnectionQueryExtendedRecord> connections, bool includeChangeInfo, CancellationToken cancellationToken)
    {
        if (!includeChangeInfo)
        {
            return null;
        }

        var ids = DtoMapper.CollectChangedBy(connections);
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, Entity>();
        }

        return await dbContext.Entities
            .AsNoTracking()
            .Where(e => ids.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, cancellationToken);
    }

    private static List<InstancePermissionDto> MapConnectionsToInstancePermissions(IEnumerable<ConnectionQueryExtendedRecord> connections, IReadOnlyDictionary<Guid, Entity>? performers)
    {
        var result = new List<InstancePermissionDto>();

        // Group connections by resource and instance
        var grouped = connections
            .Where(c => c.Instances != null && c.Instances.Any())
            .SelectMany(c => c.Instances, (connection, instance) => new { Connection = connection, Instance = instance })
            .GroupBy(x => new { x.Instance.ResourceId, x.Instance.InstanceId });

        foreach (var group in grouped)
        {
            var firstInstance = group.First().Instance;

            var dto = new InstancePermissionDto
            {
                Resource = new ResourceDto
                {
                    Id = firstInstance.ResourceId,
                    RefId = firstInstance.ResourceRefId,
                    Name = firstInstance.ResourceName,
                    Delegable = firstInstance.ResourceDelegable,
                    AccessListMode = firstInstance.ResourceAccessListMode
                },
                Instance = new InstanceDto
                {
                    RefId = firstInstance.InstanceId,
                    Type = null // TODO: InstanceType support to be added later
                },
                Permissions = group.Select(x => DtoMapper.ConvertToPermission(x.Connection, x.Instance.ChangeInfo, performers)).ToList()
            };

            result.Add(dto);
        }

        return result;
    }

    public async Task<Result<bool>> UpdateResource(Entity from, Entity to, Resource resourceObj, IEnumerable<string> rightKeys, Entity by, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        var canDelegate = await ResourceDelegationCheck(by.Id, from.Id, resourceObj.RefId, configureConnection, cancellationToken: cancellationToken);
        if (canDelegate.IsProblem)
        {
            return canDelegate.Problem;
        }

        var keys = rightKeys.ToList();
        foreach (var ruleKey in keys)
        {
            if (!canDelegate.Value.Rights.Any(a => a.Right.Key == ruleKey && a.Result))
            {
                return Problems.NotAuthorizedForDelegationRequest;
            }
        }

        List<Rule> result = await singleRightsService.TryWriteDelegationPolicyRules(from, to, resourceObj, keys, by, ignoreExistingPolicy: true, cancellationToken: cancellationToken);

        if (!result.All(r => r.CreatedSuccessfully))
        {
            return Problems.DelegationPolicyRuleWriteFailed;
        }

        return true;
    }

    public async Task<ValidationProblemInstance?> RemoveResource(Guid fromId, Guid toId, string resource, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        var resourceObj = await dbContext.Resources.AsNoTracking().FirstOrDefaultAsync(t => t.RefId == resource, cancellationToken);
        if (resourceObj == null)
        {
            return ValidationComposer.Validate(
                ResourceValidation.ResourceExists(resourceObj, resource)
            );
        }

        return await RemoveResource(fromId, toId, resourceObj.Id, configureConnection, cancellationToken);
    }

    public async Task<ValidationProblemInstance?> RemoveResource(Guid fromId, Guid toId, Guid resourceId, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnection);
        var (from, to) = await GetFromAndToEntities(fromId, toId, cancellationToken);
        var problem = ValidateWriteOpInput(from, to, options);
        if (problem is { })
        {
            return problem;
        }

        var assignment = await dbContext.Assignments
            .AsNoTracking()
            .Include(a => a.From)
            .Include(a => a.To)
            .Where(a => a.FromId == fromId)
            .Where(a => a.ToId == toId)
            .Where(a => a.RoleId == RoleConstants.Rightholder)
            .FirstOrDefaultAsync(cancellationToken);

        if (assignment is null)
        {
            return await ValidateResourceNotHeldViaClientDelegation(fromId, toId, resourceId, cancellationToken);
        }

        problem = ValidateWriteOpInput(assignment.From, assignment.To, options);
        if (problem is { })
        {
            return problem;
        }

        var existingAssignmentResources = await dbContext.AssignmentResources
            .AsTracking()
            .Where(a => a.AssignmentId == assignment.Id)
            .Where(a => a.ResourceId == resourceId)
            .FirstOrDefaultAsync(cancellationToken);

        if (existingAssignmentResources is null)
        {
            return await ValidateResourceNotHeldViaClientDelegation(fromId, toId, resourceId, cancellationToken);
        }

        var newVersion = await singleRightsService.ClearPolicyRules(existingAssignmentResources.PolicyPath, existingAssignmentResources.PolicyVersion, cancellationToken);
        existingAssignmentResources.PolicyVersion = newVersion;
        await AccessRemovedNotification.Upsert(
            dbContext,
            fromId,
            toId,
            resourceId,
            null,
            appsettings?.Value?.Notifications?.AccessRemovedNotifyInSeconds ?? AccessRemovedNotification.DefaultNotifyInSeconds,
            cancellationToken
        );

        dbContext.Remove(existingAssignmentResources);
        await dbContext.SaveChangesAsync(cancellationToken);

        return null;
    }

    private async Task<ValidationProblemInstance?> ValidateResourceNotHeldViaClientDelegation(Guid fromId, Guid toId, Guid resourceId, CancellationToken cancellationToken)
    {
        var hasClientDelegatedResource = await dbContext.DelegationResources
            .AsNoTracking()
            .AnyAsync(dr => dr.Delegation.From.FromId == fromId && dr.Delegation.To.ToId == toId && dr.ResourceId == resourceId, cancellationToken);

        return ValidationComposer.Validate(
            ResourceValidation.ResourceNotRevocableViaClientDelegation(hasClientDelegatedResource)
        );
    }
    #endregion

    #region Packages

    public async Task<Result<IEnumerable<PackagePermissionDto>>> GetPackages(Guid party, Guid? fromId, Guid? toId, Action<ConnectionOptions>? configureConnections = null, CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnections);
        var (from, to) = await GetFromAndToEntities(fromId, toId, cancellationToken);
        var problem = ValidateReadOpInput(fromId, from, toId, to, options);
        if (problem is { })
        {
            if (problem.ErrorCode == Problems.PartyNotFound.ErrorCode)
            {
                return new List<PackagePermissionDto>();
            }

            return problem;
        }

        var direction = party == fromId
            ? ConnectionQueryDirection.ToOthers
            : ConnectionQueryDirection.FromOthers;

        var includeChangeInfo = await IsChangeInfoEnabled(cancellationToken);

        var connections = await connectionQuery.GetConnectionsAsync(
        new ConnectionQueryFilter()
        {
            FromIds = fromId.HasValue ? [fromId.Value] : null,
            ToIds = toId.HasValue ? [toId.Value] : null,
            EnrichEntities = true,
            IncludeSubConnections = true,
            IncludeKeyRole = true,
            IncludeMainUnitConnections = true,
            IncludeDelegation = true,
            IncludePackages = true,
            IncludeResources = false,
            EnrichPackageResources = false,
            ExcludeDeleted = false,
            IncludeChangeInfo = includeChangeInfo,
        },
        direction,
        cancellationToken
        );

        var performers = await GetPerformers(connections, includeChangeInfo, cancellationToken);
        return DtoMapper.ConvertPackages(connections, performers);
    }

    public async Task<Result<AssignmentPackageDto>> AddPackage(Guid fromId, Guid toId, Guid packageId, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        return await AddPackage(fromId, toId, packageId, "packageId", configureConnection, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ProblemInstance?> ValidatePackageAssignment(Guid fromId, Guid toId, Guid packageId, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnection);
        var (from, to) = await GetFromAndToEntities(fromId, toId, cancellationToken);
        var problem = ValidateWriteOpInput(from, to, options);
        if (problem is { })
        {
            return problem;
        }

        Debug.Assert(from is not null);
        Debug.Assert(to is not null);

        return await ValidatePackageAssignment(from, to, packageId, "packageId", configureConnection, cancellationToken);
    }

    /// <summary>
    /// The checks <see cref="AddPackage(Guid, Guid, Guid, string, Action{ConnectionOptions}?, CancellationToken)"/> makes
    /// before it writes, apart from the connection: the authenticated user may assign the package on behalf of
    /// <paramref name="from"/>, and the package can be assigned from and to the entity types of the two parties.
    /// </summary>
    private async Task<ProblemInstance?> ValidatePackageAssignment(Entity from, Entity to, Guid packageId, string queryParamName, Action<ConnectionOptions>? configureConnection, CancellationToken cancellationToken)
    {
        var check = await CheckPackage(from.Id, packageIds: [packageId], configureConnection, cancellationToken);
        if (check.IsProblem)
        {
            return check.Problem;
        }

        return ValidationComposer.Validate(
            PackageValidation.AuthorizePackageAssignment(check.Value),
            PackageValidation.PackageIsAssignableTo(check.Value.Select(p => p.Package.Urn), to.Type, queryParamName),
            PackageValidation.PackageIsAssignableFrom(check.Value.Select(p => p.Package.Urn), from.Type, queryParamName)
        );
    }

    public async Task<Result<AssignmentPackageDto>> AddPackage(Guid fromId, Guid toId, string packageUrn, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        if (PackageConstants.TryGetByUrn(packageUrn, out var package))
        {
            return await AddPackage(fromId, toId, package.Id, "package", configureConnection, cancellationToken);
        }

        package = null; // TryGetByUrn returned false, so we shouldn't use its return value
        var problem = ValidationComposer.Validate(PackageValidation.PackageExists(package, packageUrn));
        Debug.Assert(problem is not null); // PackageExists produces error since package is null
        return problem;
    }

    public async Task<ValidationProblemInstance?> RemovePackage(Guid fromId, Guid toId, string packageUrn, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        if (PackageConstants.TryGetByUrn(packageUrn, out var package))
        {
            return await RemovePackage(fromId, toId, package, configureConnection, cancellationToken);
        }

        return ValidationComposer.Validate(PackageValidation.PackageExists(package, packageUrn));
    }

    public async Task<ValidationProblemInstance?> RemovePackage(Guid fromId, Guid toId, Guid packageId, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnection);
        var (from, to) = await GetFromAndToEntities(fromId, toId, cancellationToken);
        var problem = ValidateWriteOpInput(from, to, options);
        if (problem is { })
        {
            return problem;
        }

        var assignment = await dbContext.Assignments
            .AsNoTracking()
            .Include(a => a.From)
            .Include(a => a.To)
            .Where(a => a.FromId == fromId)
            .Where(a => a.ToId == toId)
            .Where(a => a.RoleId == RoleConstants.Rightholder)
            .FirstOrDefaultAsync(cancellationToken);

        if (assignment is null)
        {
            return null;
        }

        problem = ValidateWriteOpInput(assignment.From, assignment.To, options);
        if (problem is { })
        {
            return problem;
        }

        var existingAssignmentPackages = await dbContext.AssignmentPackages
            .AsTracking()
            .Where(a => a.AssignmentId == assignment.Id)
            .Where(a => a.PackageId == packageId)
            .FirstOrDefaultAsync(cancellationToken);

        if (existingAssignmentPackages is null)
        {
            return null;
        }

        dbContext.Remove(existingAssignmentPackages);
        await AccessRemovedNotification.Upsert(
            dbContext,
            fromId,
            toId,
            null,
            packageId,
            appsettings?.Value?.Notifications?.AccessRemovedNotifyInSeconds ?? AccessRemovedNotification.DefaultNotifyInSeconds,
            cancellationToken
        );

        await dbContext.SaveChangesAsync(cancellationToken);

        return null;
    }

    private async Task<Result<AssignmentPackageDto>> AddPackage(Guid fromId, Guid toId, Guid packageId, string queryParamName, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnection);
        var (from, to) = await GetFromAndToEntities(fromId, toId, cancellationToken);
        var problem = ValidateWriteOpInput(from, to, options);
        if (problem is { })
        {
            return problem;
        }

        Debug.Assert(from is not null);
        Debug.Assert(to is not null);

        var connection = await Get(fromId, fromId, toId, configureConnections: configureConnection, cancellationToken: cancellationToken);
        if (!connection.IsSuccess)
        {
            return Problems.MissingConnection;
        }

        if (!connection.Value.Any() && to.TypeId != EntityTypeConstants.SystemUser)
        {
            return Problems.MissingConnection;
        }

        var assignmentProblem = await ValidatePackageAssignment(from, to, packageId, queryParamName, configureConnection, cancellationToken);
        if (assignmentProblem is { })
        {
            return assignmentProblem;
        }

        // A concurrent request can create the same assignment or assignment package between the lookup and the save.
        // On conflict the attempt runs again and finds the rows the other request committed.
        return await dbContext.RetryOnConcurrentWriteConflict(async () =>
        {
            // Look for existing direct rightholder assignment
            var assignment = await dbContext.Assignments
                .AsNoTracking()
                .Where(a => a.FromId == fromId)
                .Where(a => a.ToId == toId)
                .Where(a => a.RoleId == RoleConstants.Rightholder.Id)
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
            else
            {
                var existingAssignmentPackage = await dbContext.AssignmentPackages
                    .AsNoTracking()
                    .Where(a => a.AssignmentId == assignment.Id)
                    .Where(a => a.PackageId == packageId)
                    .FirstOrDefaultAsync(cancellationToken);

                if (existingAssignmentPackage is { })
                {
                    return DtoMapper.Convert(existingAssignmentPackage);
                }
            }

            var newAssignmentPackage = new AssignmentPackage()
            {
                AssignmentId = assignment.Id,
                PackageId = packageId,
            };

            await dbContext.AssignmentPackages.AddAsync(newAssignmentPackage, cancellationToken);

            // System users cannot receive notifications.
            if (to.TypeId == EntityTypeConstants.SystemUser)
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                return DtoMapper.Convert(newAssignmentPackage);
            }

            await AccessAddedNotification.Upsert(
                dbContext,
                fromId,
                toId,
                null,
                packageId,
                appsettings?.Value?.Notifications?.AccessAddedNotifyInSeconds ?? AccessAddedNotification.DefaultNotifyInSeconds,
                cancellationToken
            );

            await dbContext.SaveChangesWithOutboxRetry(
                () => AccessAddedNotification.Upsert(
                    dbContext,
                    fromId,
                    toId,
                    null,
                    packageId,
                    appsettings?.Value?.Notifications?.AccessAddedNotifyInSeconds ?? AccessAddedNotification.DefaultNotifyInSeconds,
                    cancellationToken),
                cancellationToken);

            return DtoMapper.Convert(newAssignmentPackage);
        });
    }

    public async Task<Result<IEnumerable<AccessPackageDto.AccessPackageDtoCheck>>> CheckPackage(Guid party, IEnumerable<Guid>? packageIds = null, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        if (auditAccessor.AuditValues is null)
        {
            throw new InvalidOperationException("Audit values are required for delegation checks.");
        }

        var assignablePackages = await dbContext.GetAssignableAccessPackages(
            party,
            auditAccessor.AuditValues.ChangedBy,
            packageIds,
            includeAdosSubunitInheritance: lifecycleFeatures.AdosSubunitInheritance,
            ct: cancellationToken
        );

        var result = assignablePackages.GroupBy(p => p.Package.Id).Select(group =>
        {
            var firstPackage = group.First();
            return new AccessPackageDto.AccessPackageDtoCheck
            {
                Package = new AccessPackageDto
                {
                    Id = firstPackage.Package.Id,
                    Urn = firstPackage.Package.Urn,
                    AreaId = firstPackage.Package.AreaId
                },
                Result = group.Any(p => p.Result),
                Reasons = group.Select(p => new AccessPackageDto.AccessPackageDtoCheck.Reason
                {
                    Description = p.Reason.Description,
                    RoleId = p.Reason.RoleId,
                    RoleUrn = p.Reason.RoleUrn,
                    FromId = p.Reason.FromId,
                    FromName = p.Reason.FromName,
                    ToId = p.Reason.ToId,
                    ToName = p.Reason.ToName,
                    ViaId = p.Reason.ViaId,
                    ViaName = p.Reason.ViaName,
                    ViaRoleId = p.Reason.ViaRoleId,
                    ViaRoleUrn = p.Reason.ViaRoleUrn
                })
            };
        }).ToList();

        // If packageIds were provided, ensure that all requested packages are represented in the result, otherwise return problem details.
        if (packageIds != null)
        {
            var missingPackageIds = packageIds.Except(result.Select(r => r.Package.Id)).ToList();
            if (missingPackageIds.Any())
            {
                return Problems.DelegationCheckFailureInvalidPackage;
            }
        }

        return result;
    }

    public async Task<Result<IEnumerable<AccessPackageDto.AccessPackageDtoCheck>>> CheckPackageForResource(Guid party, Guid authenticatedUserUuid, IEnumerable<Guid>? packageIds = null, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        var assignablePackages = await dbContext.GetAssignableAccessPackages(
            party,
            authenticatedUserUuid,
            packageIds,
            true,
            lifecycleFeatures.AdosSubunitInheritance,
            cancellationToken
        );

        return assignablePackages.GroupBy(p => p.Package.Id).Select(group =>
        {
            var firstPackage = group.First();
            return new AccessPackageDto.AccessPackageDtoCheck
            {
                Package = new AccessPackageDto
                {
                    Id = firstPackage.Package.Id,
                    Urn = firstPackage.Package.Urn,
                    AreaId = firstPackage.Package.AreaId
                },
                Result = group.Any(p => p.Result),
                Reasons = group.Select(p => new AccessPackageDto.AccessPackageDtoCheck.Reason
                {
                    Description = p.Reason.Description,
                    RoleId = p.Reason.RoleId,
                    RoleUrn = p.Reason.RoleUrn,
                    FromId = p.Reason.FromId,
                    FromName = p.Reason.FromName,
                    ToId = p.Reason.ToId,
                    ToName = p.Reason.ToName,
                    ViaId = p.Reason.ViaId,
                    ViaName = p.Reason.ViaName,
                    ViaRoleId = p.Reason.ViaRoleId,
                    ViaRoleUrn = p.Reason.ViaRoleUrn
                })
            };
        }).ToList();
    }

    public async Task<Result<IEnumerable<AccessPackageDto.AccessPackageDtoCheck>>> CheckPackage(Guid party, IEnumerable<string> packages, IEnumerable<Guid> packageIds, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        var packagesFound = packages.Select(p =>
        {
            if (PackageConstants.TryGetByUrn(p, out var package))
            {
                return package.Entity;
            }

            return null;
        }).WhereNotNull();

        var problem = ValidationComposer.Validate(PackageValidation.PackageUrnLookup(packagesFound, packages));
        if (problem is { })
        {
            return problem;
        }

        return await CheckPackage(party, [.. packageIds, .. packagesFound.Select(p => p.Id)], configureConnection, cancellationToken);
    }

    #endregion

    private Task<(Entity? From, Entity? To)> GetFromAndToEntities(Guid? fromId, Guid? toId, CancellationToken cancellationToken) =>
        ConnectionWriteValidation.GetFromAndToEntitiesAsync(dbContext, fromId, toId, cancellationToken);

    private static ValidationProblemInstance? ValidateWriteOpInput(Entity? from, Entity? to, ConnectionOptions options) =>
        ConnectionWriteValidation.ValidateWriteOpInput(from, to, options);

    private static ProblemInstance? ValidateReadOpInput(Guid? fromId, Entity? from, Guid? toId, Entity? to, ConnectionOptions options)
    {
        if (from is { })
        {
            var problem = ValidationComposer.Validate(
                EntityTypeValidation.FromIsOfType(from.TypeId, [.. options.AllowedReadFromEntityTypes])
            );

            if (problem is { })
            {
                return problem;
            }
        }

        if (to is { })
        {
            var problem = ValidationComposer.Validate(
                EntityTypeValidation.ToIsOfType(to.TypeId, [.. options.AllowedReadToEntityTypes])
            );

            if (problem is { })
            {
                return problem;
            }
        }

        if (to is null && from is null)
        {
            return Problems.ConnectionEntitiesDoNotExist;
        }

        if (toId.HasValue && to is null)
        {
            return Problems.PartyNotFound;
        }

        if (fromId.HasValue && from is null)
        {
            return Problems.PartyNotFound;
        }

        return null;
    }

    /// <inheritdoc/>
    public async Task<Result<IEnumerable<RolePermissionDto>>> GetRoles(Guid party, Guid? fromId, Guid? toId, Action<ConnectionOptions>? configureConnections, CancellationToken cancellationToken)
    {
        if (!fromId.HasValue && !toId.HasValue)
        {
            return Problems.PartyNotFound;
        }

        var direction = party == fromId
            ? ConnectionQueryDirection.ToOthers
            : ConnectionQueryDirection.FromOthers;

        var filter = new ConnectionQueryFilter()
        {
            FromIds = fromId.HasValue ? [fromId.Value] : null,
            ToIds = toId.HasValue ? [toId.Value] : null,
            EnrichEntities = true,
            IncludeSubConnections = true,
            IncludeKeyRole = true,
            IncludeMainUnitConnections = true,
            IncludeDelegation = false,
            IncludePackages = false,
            IncludeResources = false,
            EnrichPackageResources = false,
            ExcludeDeleted = false
        };

        var connections = await connectionQuery.GetConnectionsAsync(filter, direction, cancellationToken);
        return connections.Where(c => c.AssignmentId.HasValue).GroupBy(r => r.RoleId).Select(connection =>
        {
            var role = connection.First().Role;
            var permissions = connection.Select(c => DtoMapper.ConvertToPermission(c)).ToList();
            bool revocable = false;
            if (role.ProviderId == ProviderConstants.Altinn2.Id)
            {
                revocable = permissions.Any(p => p.Reason.Contains(AccessReasonFlag.Direct));
            }

            return new RolePermissionDto
            {
                Role = DtoMapper.Convert(role, revocable),
                Permissions = permissions,
            };
        }).ToList();
    }

    /// <inheritdoc/>
    public async Task<Result<IEnumerable<RoleDtoCheck>>> RoleDelegationCheck(Guid party, Guid? toId = null, bool toIsMainAdminForFrom = false, CancellationToken cancellationToken = default)
    {
        if (toId is null)
        {
            if (auditAccessor.AuditValues is null)
            {
                throw new InvalidOperationException("Audit values are required for delegation checks.");
            }

            toId = auditAccessor.AuditValues.ChangedBy;
        }

        var results = await dbContext.GetRolesForResourceDelegationCheck(
            fromId: party,
            toId: toId.Value,
            toIsMainAdminForFrom,
            includeAdosSubunitInheritance: lifecycleFeatures.AdosSubunitInheritance,
            excludeAltinn2Roles: lifecycleFeatures.DisableAltinn2Roles,
            ct: cancellationToken
        );

        var roles = await roleService.GetById(results.Select(r => r.Role.Id), cancellationToken);

        var translated = await roles.TranslateDeepAsync(
            translationService,
            TranslationConstants.DefaultLanguageCode,
            true);

        Debug.Assert(translated is not null || results.Count == 0);
        return results.GroupBy(p => p.Role.Id).Select(group =>
        {
            Debug.Assert(translated is not null);
            var firstRole = group.First();
            return new RoleDtoCheck
            {
                Role = translated.FirstOrDefault(r => r.Id == firstRole.Role.Id),
                Result = group.Any(p => p.Result),
                Reasons = group.Select(p => new RoleDtoCheck.Reason
                {
                    Description = p.Reason.Description,
                    RoleId = p.Reason.RoleId,
                    RoleUrn = p.Reason.RoleUrn,
                    FromId = p.Reason.FromId,
                    FromName = p.Reason.FromName,
                    ToId = p.Reason.ToId,
                    ToName = p.Reason.ToName,
                    ViaId = p.Reason.ViaId,
                    ViaName = p.Reason.ViaName,
                    ViaRoleId = p.Reason.ViaRoleId,
                    ViaRoleUrn = p.Reason.ViaRoleUrn
                })
            };
        }).ToList();
    }

    /// <inheritdoc />
    public async Task<Result<ResourceCheckDto>> ResourceDelegationCheck(Guid authenticatedUserUuid, Guid party, string resource, Action<ConnectionOptions>? configureConnection = null, string languageCode = "nb", bool ignoreDelegableFlag = false, bool allowMaskinportenSchema = false, CancellationToken cancellationToken = default)
    {
        // Get fromParty
        MinimalParty fromParty = await partyService.GetByUid(party, cancellationToken);

        ResourceDto? resourceDto;
        XacmlPolicy policy;
        bool isMaskinPortenSchemaResource = false;

        try
        {
            // Fetch resource
            resourceDto = await FetchResource(resource, cancellationToken);

            // Fetch policy for the resource
            policy = await GetPolicy(resource, cancellationToken);
        }
        catch (ValidationException)
        {
            return Problems.InvalidResource;
        }

        if (resourceDto.Type.Name.Equals("MaskinportenSchema", StringComparison.InvariantCultureIgnoreCase))
        {
            isMaskinPortenSchemaResource = true;
        }

        // When allowMaskinportenSchema is true, we don't want to deny delegation for MaskinportenSchema resources
        // isMaskinPortenSchema is used later to add denial reasons, so we only set it when we want to deny
        bool isMaskinPortenSchema = isMaskinPortenSchemaResource && !allowMaskinportenSchema;

        List<RightDto> rightKeys = await contextRetrievalService.GetResourcePolicyV2(resource, languageCode, cancellationToken);

        if (rightKeys is null)
        {
            return Problems.MissingMetadata;
        }

        ResourceAccessListMode accessListMode = resourceDto.AccessListMode;
        bool isResourceDelegable = ignoreDelegableFlag || resourceDto.Delegable;

        // Decompose policy into resource/tasks
        List<Models.Right> rights = DelegationCheckHelper.DecomposePolicy(policy, resource);

        // Fetch packages
        var packages = await CheckPackageForResource(party, authenticatedUserUuid, null, ConfigureConnections, cancellationToken);

        bool isMainAdminForFrom = await IsMainAdmin(party, authenticatedUserUuid, cancellationToken);

        var roles = await RoleDelegationCheck(party, authenticatedUserUuid, isMainAdminForFrom, cancellationToken);

        // Fetch resource rights
        var resources = await GetResourceRights(party, authenticatedUserUuid, resourceDto.Id, null, includeClientDelegations: false, cancellationToken: cancellationToken);

        if (packages.IsProblem)
        {
            return packages.Problem;
        }

        if (roles.IsProblem)
        {
            return roles.Problem;
        }

        ProcessTheAccessToTheRightKeys(rights, packages.Value, roles.Value, resources);

        // Map to result
        IEnumerable<RightCheckDto> checkRights = await MapFromInternalToExternalRights(rights, resource, accessListMode, fromParty, rightKeys, isResourceDelegable, isMaskinPortenSchema, cancellationToken);

        resourceDto = await resourceDto.TranslateDeepAsync(translationService, languageCode, true);
        Debug.Assert(resourceDto is not null);

        // build reult with reason based on roles, packages, resource rights and users delegable
        ResourceCheckDto resourceCheckDto = new ResourceCheckDto
        {
            Resource = resourceDto,
            Rights = checkRights
        };

        return resourceCheckDto;
    }

    /// <inheritdoc/>
    public async Task<Result<InstanceCheckDto>> InstanceDelegationCheck(Guid authenticatedUserUuid, Guid party, string resource, string instanceId, Action<ConnectionOptions>? configureConnection = null, string languageCode = "nb", CancellationToken cancellationToken = default)
    {
        // Get fromParty
        MinimalParty fromParty = await partyService.GetByUid(party, cancellationToken);

        ResourceDto? resourceDto;
        XacmlPolicy policy;
        bool isMaskinPortenSchema = false;

        try
        {
            resourceDto = await FetchResource(resource, cancellationToken);
            policy = await GetPolicy(resource, cancellationToken);
        }
        catch (ValidationException)
        {
            return Problems.InvalidResource;
        }

        if (resourceDto.Type.Name.Equals("MaskinportenSchema", StringComparison.InvariantCultureIgnoreCase))
        {
            isMaskinPortenSchema = true;
        }

        List<RightDto> rightKeys = await contextRetrievalService.GetResourcePolicyV2(resource, languageCode, cancellationToken);
        if (rightKeys is null)
        {
            return Problems.MissingMetadata;
        }

        ResourceAccessListMode accessListMode = resourceDto.AccessListMode;
        bool isResourceDelegable = resourceDto.Delegable;

        List<Models.Right> rights = DelegationCheckHelper.DecomposePolicy(policy, resource);

        var packages = await CheckPackageForResource(party, authenticatedUserUuid, null, configureConnection, cancellationToken);

        bool isMainAdminForFrom = await IsMainAdmin(party, authenticatedUserUuid, cancellationToken);

        var roles = await RoleDelegationCheck(party, authenticatedUserUuid, isMainAdminForFrom, cancellationToken);
        var resources = await GetResourceRights(party, authenticatedUserUuid, resourceDto.Id, null, includeClientDelegations: false, cancellationToken: cancellationToken);
        var instances = await GetInstanceRights(party, authenticatedUserUuid, resourceDto.Id, instanceId, RoleConstants.Rightholder, cancellationToken: cancellationToken);

        if (packages.IsProblem)
        {
            return packages.Problem;
        }

        if (roles.IsProblem)
        {
            return roles.Problem;
        }

        ProcessTheAccessToTheRightKeys(rights, packages.Value, roles.Value, resources, instances);

        // Map to result
        IEnumerable<RightCheckDto> checkRights = await MapFromInternalToExternalRights(rights, resource, accessListMode, fromParty, rightKeys, isResourceDelegable, isMaskinPortenSchema, cancellationToken);

        resourceDto = await resourceDto.TranslateDeepAsync(translationService, languageCode, true);
        Debug.Assert(resourceDto is not null);

        // build result with resource, instance and rights
        InstanceCheckDto instanceCheckDto = new InstanceCheckDto
        {
            Resource = resourceDto,
            Instance = new InstanceDto
            {
                RefId = instanceId,
                Type = null
            },
            Rights = checkRights
        };

        return instanceCheckDto;
    }

    private async Task<bool> IsMainAdmin(Guid fromId, Guid authenticatedUserUuid, CancellationToken cancellationToken)
    {
        var connectionsToFromParty = await connectionQuery.GetConnectionsAsync(
            new ConnectionQueryFilter()
            {
                FromIds = [fromId],
                ToIds = [authenticatedUserUuid],
                IncludeKeyRole = true,
                IncludeMainUnitConnections = true,
                IncludeSubConnections = true,
                IncludePackages = true,
                IncludeDelegation = false,
                EnrichEntities = false,
            },
            ConnectionQueryDirection.FromOthers,
            cancellationToken
        );
        return connectionsToFromParty.Any(c => c.RoleId == RoleConstants.MainAdministratorA2.Id || c.Packages.Any(p => p.Id == PackageConstants.MainAdministrator.Id));
    }

    private async Task<RightCheckDto> MapFromInternalToExternalRight(Models.Right right, string resource, ResourceAccessListMode accessListMode, MinimalParty fromParty, List<RightDto> rightKeys, bool isResourceDelegable, bool isMaskinPortenSchema, CancellationToken cancellationToken)
    {
        RightDto? rightKey = rightKeys.FirstOrDefault(r => r.Key == right.Key);
        if (rightKey is null)
        {
            rightKey = new RightDto
            {
                Key = right.Key
            };
        }

        if (DelegationCheckHelper.IsAccessListModeEnabledAndApplicable(accessListMode, fromParty.PartyType))
        {
            if (rightKey.Action is not null)
            {
                AccessListAuthorizationRequest accessListAuthorizationRequest = new AccessListAuthorizationRequest
                {
                    Subject = PartyUrn.PartyUuid.Create(fromParty.PartyUuid),
                    Resource = ResourceIdUrn.ResourceId.Create(ResourceIdentifier.CreateUnchecked(resource)),
                    Action = ActionUrn.ActionId.Create(ActionIdentifier.CreateUnchecked(rightKey.Action.Value))
                };

                AccessListAuthorizationResponse accessListAuthorizationResponse = await accessListsAuthorizationClient.AuthorizePartyForAccessList(accessListAuthorizationRequest, cancellationToken);
                AccessListAuthorizationResult accessListAuthorizationResult = accessListAuthorizationResponse.Result;
                if (accessListAuthorizationResult != AccessListAuthorizationResult.Authorized)
                {
                    right.AccessListDenied = true;
                }
            }
            else
            {
                right.AccessListDenied = true;
            }
        }

        RightCheckDto currentAction = new RightCheckDto
        {
            Right = rightKey,
            Result = false
        };

        List<RightCheckDto.Permision> permisions = [];
        if (right.PackageAllowAccess.Count == 0 && right.RoleAllowAccess.Count == 0 && right.ResourceAllowAccess.Count == 0)
        {
            currentAction.Result = false;

            permisions.AddRange(right.PackageDenyAccess);
            permisions.AddRange(right.RoleDenyAccess);

            permisions.Add(new RightCheckDto.Permision
            {
                Description = "Missing-Resource",
                PermisionKey = DelegationCheckReasonCode.MissingDelegationAccess
            });
        }
        else
        {
            currentAction.Result = true;

            ProcessPackageAllowAccessReasons(right.PackageAllowAccess, permisions);
            ProcessRoleAllowAccessReasons(right.RoleAllowAccess, permisions);
            ProcessResourceAllowAccessReasons(right.ResourceAllowAccess, permisions);
        }

        if (!isResourceDelegable)
        {
            currentAction.Result = false;
            RightCheckDto.Permision permision = new RightCheckDto.Permision
            {
                Description = $"Resource-NotDelegable",
                PermisionKey = DelegationCheckReasonCode.ResourceNotDelegable,
            };
            permisions.Add(permision);
        }

        if (isMaskinPortenSchema)
        {
            currentAction.Result = false;
            RightCheckDto.Permision permision = new RightCheckDto.Permision
            {
                Description = $"Resource-MaskinportenSchema",
                PermisionKey = DelegationCheckReasonCode.ResourceIsMaskinPortenSchema,
            };
            permisions.Add(permision);
        }

        if (right.AccessListDenied == true)
        {
            currentAction.Result = false;
            RightCheckDto.Permision permision = new RightCheckDto.Permision
            {
                Description = "Resource-AccessList-Enabled-NotListed",
                PermisionKey = DelegationCheckReasonCode.AccessListValidationFail,
            };
            permisions.Add(permision);
        }

        HashSet<DelegationCheckReasonCode> reasonKeys = [];

        foreach (var permision in permisions)
        {
            reasonKeys.Add(permision.PermisionKey);
        }

        currentAction.ReasonCodes = reasonKeys;

        return currentAction;
    }

    private void ProcessResourceAllowAccessReasons(List<RightPermission> resourceRightsAllowAccess, List<RightCheckDto.Permision> permisions)
    {
        if (resourceRightsAllowAccess.Count > 0)
        {
            foreach (var resourceRightAllowAccess in resourceRightsAllowAccess)
            {
                foreach (var resourceRightPermission in resourceRightAllowAccess.Permissions)
                {
                    RightCheckDto.Permision permision = new RightCheckDto.Permision
                    {
                        Description = "Access-Resource",
                        PermisionKey = DelegationCheckReasonCode.DelegationAccess,
                        FromName = resourceRightPermission.From?.Name,
                        FromId = resourceRightPermission.From?.Id,
                        ToName = resourceRightPermission.To?.Name,
                        ToId = resourceRightPermission.To?.Id,
                        RoleId = resourceRightPermission.Role?.Id,
                        RoleUrn = resourceRightPermission.Role?.Urn,

                        ViaId = resourceRightPermission.Via?.Id,
                        ViaName = resourceRightPermission.Via?.Name,
                        ViaRoleId = resourceRightPermission.ViaRole?.Id,
                        ViaRoleUrn = resourceRightPermission.ViaRole?.Urn
                    };

                    permisions.Add(permision);
                }
            }
        }
    }

    /// <inheritdoc />
    public async Task<Result<bool>> AddResource(Entity from, Entity to, Resource resourceObj, RightKeyListDto rightKeys, Entity by, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        if (resourceObj is null)
        {
            return Problems.InvalidResource;
        }

        if (rightKeys?.DirectRightKeys is null || !rightKeys.DirectRightKeys.Any())
        {
            return Problems.MissingRightKey;
        }

        var canDelegate = await ResourceDelegationCheck(by.Id, from.Id, resourceObj.RefId, configureConnection, cancellationToken: cancellationToken);
        if (canDelegate.IsProblem)
        {
            return canDelegate.Problem;
        }

        var keys = rightKeys.DirectRightKeys.ToList();
        foreach (var rightKey in keys)
        {
            if (!canDelegate.Value.Rights.Any(a => a.Right.Key == rightKey && a.Result))
            {
                return Problems.NotAuthorizedForDelegationRequest;
            }
        }

        var connection = await Get(from.Id, from.Id, to.Id, configureConnections: configureConnection, cancellationToken: cancellationToken);
        if (!connection.IsSuccess)
        {
            return Problems.MissingConnection;
        }

        if (!connection.Value.Any() && to.TypeId != EntityTypeConstants.SystemUser)
        {
            return Problems.MissingConnection;
        }

        List<Rule> result = await singleRightsService.TryWriteDelegationPolicyRules(from, to, resourceObj, keys, by, ignoreExistingPolicy: false, cancellationToken: cancellationToken);

        if (!result.All(r => r.CreatedSuccessfully))
        {
            return Problems.DelegationPolicyRuleWriteFailed;
        }

        if (resourceObj is { })
        {
            await AccessAddedNotification.Upsert(
                dbContext,
                from.Id,
                to.Id,
                resourceObj.Id,
                null,
                appsettings?.Value?.Notifications?.AccessAddedNotifyInSeconds ?? AccessAddedNotification.DefaultNotifyInSeconds,
                cancellationToken
            );

            await dbContext.SaveChangesWithOutboxRetry(
                () => AccessAddedNotification.Upsert(
                    dbContext,
                    from.Id,
                    to.Id,
                    resourceObj.Id,
                    null,
                    appsettings?.Value?.Notifications?.AccessAddedNotifyInSeconds ?? AccessAddedNotification.DefaultNotifyInSeconds,
                    cancellationToken),
                cancellationToken);
        }

        return true;
    }

    /// <inheritdoc />
    public async Task<Result<bool>> AddInstance(Entity from, Entity to, Resource resourceObj, string instanceId, RightKeyListDto rightKeys, Entity by, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        Debug.Assert(resourceObj is not null);
        var canDelegate = await InstanceDelegationCheck(by.Id, from.Id, resourceObj.RefId, instanceId, configureConnection, cancellationToken: cancellationToken);
        if (canDelegate.IsProblem)
        {
            return canDelegate.Problem;
        }

        var keys = rightKeys.DirectRightKeys.ToList();
        foreach (var rightKey in keys)
        {
            if (!canDelegate.Value.Rights.Any(a => a.Right.Key == rightKey && a.Result))
            {
                return Problems.NotAuthorizedForDelegationRequest;
            }
        }

        var connection = await Get(from.Id, from.Id, to.Id, configureConnections: configureConnection, cancellationToken: cancellationToken);
        if (!connection.IsSuccess || !connection.Value.Any())
        {
            return Problems.MissingConnection;
        }

        List<InstanceRule> result = await singleRightsService.TryWriteInstanceDelegationPolicyRules(from, to, resourceObj, instanceId, keys, by, ignoreExistingPolicy: false, cancellationToken: cancellationToken);

        if (!result.All(r => r.CreatedSuccessfully))
        {
            return Problems.DelegationPolicyRuleWriteFailed;
        }

        if (resourceObj is { })
        {
            await InstanceAddedNotification.Upsert(
                dbContext,
                from.Id,
                to.Id,
                resourceObj.Id,
                instanceId,
                appsettings?.Value?.Notifications?.InstanceAddedNotifyInSeconds ?? InstanceAddedNotification.DefaultNotifyInSeconds,
                cancellationToken
            );

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    public async Task<Result<bool>> UpdateInstance(Entity from, Entity to, Resource resourceObj, string instanceId, IEnumerable<string> rightKeys, Entity by, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        Debug.Assert(resourceObj is not null);
        var canDelegate = await InstanceDelegationCheck(by.Id, from.Id, resourceObj.RefId, instanceId, ConfigureConnections, cancellationToken: cancellationToken);
        if (canDelegate.IsProblem)
        {
            return canDelegate.Problem;
        }

        var keys = rightKeys.ToList();
        foreach (var rightKey in keys)
        {
            if (!canDelegate.Value.Rights.Any(a => a.Right.Key == rightKey && a.Result))
            {
                return Problems.NotAuthorizedForDelegationRequest;
            }
        }

        List<InstanceRule> result = await singleRightsService.TryWriteInstanceDelegationPolicyRules(from, to, resourceObj, instanceId, keys, by, ignoreExistingPolicy: true, cancellationToken: cancellationToken);

        if (!result.All(r => r.CreatedSuccessfully))
        {
            return Problems.DelegationPolicyRuleWriteFailed;
        }

        return true;
    }

    public async Task<ValidationProblemInstance?> RemoveInstance(Guid fromId, Guid toId, string resource, string instanceId, Action<ConnectionOptions>? configureConnection = null, CancellationToken cancellationToken = default)
    {
        var resourceObj = await dbContext.Resources.AsNoTracking().FirstOrDefaultAsync(t => t.RefId == resource, cancellationToken);
        if (resourceObj == null)
        {
            return ValidationComposer.Validate(
                ResourceValidation.ResourceExists(resourceObj, resource)
            );
        }

        var options = new ConnectionOptions(configureConnection);
        var (from, to) = await GetFromAndToEntities(fromId, toId, cancellationToken);
        var problem = ValidateWriteOpInput(from, to, options);
        if (problem is { })
        {
            return problem;
        }

        var assignment = await dbContext.Assignments
            .AsNoTracking()
            .Include(a => a.From)
            .Include(a => a.To)
            .Where(a => a.FromId == fromId)
            .Where(a => a.ToId == toId)
            .Where(a => a.RoleId == RoleConstants.Rightholder)
            .FirstOrDefaultAsync(cancellationToken);

        if (assignment is null)
        {
            return null;
        }

        problem = ValidateWriteOpInput(assignment.From, assignment.To, options);
        if (problem is { })
        {
            return problem;
        }

        var existingAssignmentInstance = await dbContext.AssignmentInstances
            .AsTracking()
            .Where(a => a.AssignmentId == assignment.Id)
            .Where(a => a.ResourceId == resourceObj.Id)
            .Where(a => a.InstanceId == instanceId)
            .FirstOrDefaultAsync(cancellationToken);

        if (existingAssignmentInstance is null)
        {
            return null;
        }

        var newVersion = await singleRightsService.ClearPolicyRules(existingAssignmentInstance.PolicyPath, existingAssignmentInstance.PolicyVersion, cancellationToken);
        existingAssignmentInstance.PolicyVersion = newVersion;

        dbContext.Remove(existingAssignmentInstance);
        await InstanceRemovedNotification.Upsert(
            dbContext,
            fromId,
            toId,
            resourceObj.Id,
            instanceId,
            appsettings?.Value?.Notifications?.InstanceRemovedNotifyInSeconds ?? InstanceRemovedNotification.DefaultNotifyInSeconds,
            cancellationToken
        );

        await dbContext.SaveChangesAsync(cancellationToken);

        return null;
    }

    private void ProcessRoleAllowAccessReasons(List<RoleDtoCheck> rolesAllowAccess, List<RightCheckDto.Permision> permisions)
    {
        if (rolesAllowAccess.Count > 0)
        {
            foreach (var roleAllowAccess in rolesAllowAccess)
            {
                foreach (var roleReason in roleAllowAccess.Reasons)
                {
                    RightCheckDto.Permision permison = new RightCheckDto.Permision
                    {
                        Description = roleReason.Description,
                        PermisionKey = DelegationCheckReasonCode.RoleAccess,
                        FromName = roleReason.FromName,
                        FromId = roleReason.FromId,
                        ToId = roleReason.ToId,
                        RoleId = roleReason.RoleId,
                        RoleUrn = roleReason.RoleUrn,
                        ToName = roleReason.ToName,
                        ViaId = roleReason.ViaId,
                        ViaName = roleReason.ViaName,
                        ViaRoleId = roleReason.ViaRoleId,
                        ViaRoleUrn = roleReason.ViaRoleUrn,
                    };

                    permisions.Add(permison);
                }
            }
        }
    }

    private void ProcessPackageAllowAccessReasons(List<AccessPackageDto.AccessPackageDtoCheck> packagesAllowAccess, List<RightCheckDto.Permision> reasons)
    {
        if (packagesAllowAccess.Count > 0)
        {
            foreach (var packageAllowAccess in packagesAllowAccess)
            {
                foreach (var packageReason in packageAllowAccess.Reasons)
                {
                    RightCheckDto.Permision permision = new RightCheckDto.Permision
                    {
                        Description = packageReason.Description,
                        PermisionKey = DelegationCheckReasonCode.PackageAccess,
                        FromName = packageReason.FromName,
                        PackageId = packageAllowAccess.Package.Id,
                        PackageUrn = packageAllowAccess.Package.Urn,
                        FromId = packageReason.FromId,
                        ToId = packageReason.ToId,
                        RoleId = packageReason.RoleId,
                        RoleUrn = packageReason.RoleUrn,
                        ToName = packageReason.ToName,
                        ViaId = packageReason.ViaId,
                        ViaName = packageReason.ViaName,
                        ViaRoleId = packageReason.ViaRoleId,
                        ViaRoleUrn = packageReason.ViaRoleUrn,
                    };

                    reasons.Add(permision);
                }
            }
        }
    }

    private async Task<IEnumerable<RightCheckDto>> MapFromInternalToExternalRights(List<Models.Right> rights, string resource, ResourceAccessListMode accessListMode, MinimalParty fromParty, List<RightDto> rightKeys, bool isResourceDelegable, bool isMaskinportenSchema, CancellationToken cancellationToken = default)
    {
        List<RightCheckDto> result = [];

        foreach (var right in rights)
        {
            result.Add(await MapFromInternalToExternalRight(right, resource, accessListMode, fromParty, rightKeys, isResourceDelegable, isMaskinportenSchema, cancellationToken));
        }

        return result;
    }

    private void ProcessTheAccessToTheRightKeys(List<Models.Right> rights, IEnumerable<AccessPackageDto.AccessPackageDtoCheck> packages, IEnumerable<RoleDtoCheck> roles, List<ResourceRightDto> resources, List<InstanceRightDto>? instances = null)
    {
        foreach (var right in rights)
        {
            foreach (var accessorUrn in right.AccessorUrns)
            {
                AccessPackageDto.AccessPackageDtoCheck? package = packages.FirstOrDefault(p => p.Package.Urn.Equals(accessorUrn, StringComparison.InvariantCultureIgnoreCase));
                RoleDtoCheck? role = roles.FirstOrDefault(r => r.Role.Urn.Equals(accessorUrn, StringComparison.InvariantCultureIgnoreCase));
                if (role == null && package == null)
                {
                    role = roles.FirstOrDefault(r => accessorUrn.Equals(r.Role.LegacyUrn, StringComparison.InvariantCultureIgnoreCase));
                }

                if (package != null)
                {
                    if (package.Result)
                    {
                        right.PackageAllowAccess.Add(package);
                    }
                    else
                    {
                        RightCheckDto.Permision permision = new RightCheckDto.Permision
                        {
                            Description = $"Missing-Package",
                            PermisionKey = DelegationCheckReasonCode.MissingPackageAccess,
                            PackageId = package.Package.Id,
                            PackageUrn = package.Package.Urn
                        };

                        right.PackageDenyAccess.Add(permision);
                    }
                }

                if (role != null)
                {
                    if (role.Result)
                    {
                        right.RoleAllowAccess.Add(role);
                    }
                    else
                    {
                        RightCheckDto.Permision permision = new RightCheckDto.Permision
                        {
                            Description = $"Missing-Role",
                            PermisionKey = DelegationCheckReasonCode.MissingRoleAccess,
                            RoleId = role.Role.Id,
                            RoleUrn = role.Role.Urn,
                        };

                        right.RoleDenyAccess.Add(permision);
                    }
                }
            }

            foreach (var resource in resources)
            {
                if (resource.Rights.Any(r => r.Right.Key == right.Key))
                {
                    right.ResourceAllowAccess.Add(resource.Rights.First(r => r.Right.Key == right.Key));
                }
            }

            // Process instance-specific rights if provided
            if (instances != null)
            {
                foreach (var instance in instances)
                {
                    if (instance.Rights.Any(r => r.Right.Key == right.Key))
                    {
                        right.ResourceAllowAccess.Add(instance.Rights.First(r => r.Right.Key == right.Key));
                    }
                }
            }
        }
    }

    private Action<ConnectionOptions> ConfigureConnections { get; } = options =>
    {
        options.AllowedWriteFromEntityTypes = [EntityTypeConstants.Organization];
        options.AllowedWriteToEntityTypes = [EntityTypeConstants.Organization, EntityTypeConstants.Person];
        options.AllowedReadFromEntityTypes = [EntityTypeConstants.Organization, EntityTypeConstants.Person];
        options.AllowedReadToEntityTypes = [EntityTypeConstants.Organization, EntityTypeConstants.Person];
        options.FilterFromEntityTypes = [];
        options.FilterToEntityTypes = [];
    };

    private async Task<ResourceDto> FetchResource(string resource, CancellationToken cancellationToken)
    {
        Resource? resourceObj = await dbContext.Resources
            .AsNoTracking()
            .Include(r => r.Type)
            .Include(r => r.Provider)
                .ThenInclude(p => p.Type)
            .SingleOrDefaultAsync(r => r.RefId == resource, cancellationToken);

        if (resourceObj is null)
        {
            throw new ValidationException($"Resource with id '{resource}' not found");
        }

        return DtoMapper.Convert(resourceObj);
    }

    private async Task<XacmlPolicy> GetPolicy(string resource, CancellationToken cancellationToken = default)
    {
        XacmlPolicy? policy = null;

        if (string.IsNullOrEmpty(resource))
        {
            throw new ValidationException($"Resource cannot be null or empty");
        }

        bool isApp = DelegationCheckHelper.IsAppResource(resource, out string? org, out string? app);

        if (isApp)
        {
            policy = await policyRetrievalPoint.GetPolicyAsync(org, app, cancellationToken);
        }
        else
        {
            policy = await policyRetrievalPoint.GetPolicyAsync(resource, cancellationToken);
        }

        if (policy == null)
        {
            throw new ValidationException($"No valid policy found for the specified resource");
        }

        return policy;
    }

    private static ValidationProblemBuilder CheckFromAndToIsNotNull(Entity? from, Entity? to)
    {
        ValidationProblemBuilder errorBuilder = default;
        if (from is null)
        {
            errorBuilder.Add(ValidationErrors.EntityNotExists, "$QUERY/from");
        }

        if (to is null)
        {
            errorBuilder.Add(ValidationErrors.EntityNotExists, "$QUERY/to");
        }

        return errorBuilder;
    }

    private static ValidationProblemBuilder CheckFromAndToIsValidConnectingOldSIToEmailSI(Entity from, Entity to)
    {
        ValidationProblemBuilder errorBuilder = default;

        // Guaranteed non-null here: TryBuild above returned false, so both from/to passed their null guards. Check that the variants are correct for a self-registration connection: from should be SI and to should be SI_EMAIL
        if (from!.VariantId != EntityVariantConstants.SI)
        {
            errorBuilder.Add(ValidationErrors.DisallowedEntityType, "$QUERY/from", [new($"{from.Id}", $"Entity must be variant '{EntityVariantConstants.SI.Entity.Name}'.")]);
        }

        if (to!.VariantId != EntityVariantConstants.SI_EMAIL)
        {
            errorBuilder.Add(ValidationErrors.DisallowedEntityType, "$QUERY/to", [new($"{to.Id}", $"Entity must be variant '{EntityVariantConstants.SI_EMAIL.Entity.Name}'.")]);
        }

        return errorBuilder;
    }

    private static ValidationProblemBuilder CheckFromAndToIsValidRegisterSelfIdentifiedRoleToUser(Entity from, Entity to)
    {
        ValidationProblemBuilder errorBuilder = default;

        // If from and to are the same this is only for the sub variants EMAIL and EDU
        if (from!.VariantId != EntityVariantConstants.SI_EDU && from.VariantId != EntityVariantConstants.SI_EMAIL)
        {
            errorBuilder.Add(ValidationErrors.DisallowedEntityType, "$QUERY/from", [new($"{from.Id}", $"Entity must be variant '{EntityVariantConstants.SI_EDU.Entity.Name}' or '{EntityVariantConstants.SI_EMAIL.Entity.Name}'.")]);
            errorBuilder.Add(ValidationErrors.DisallowedEntityType, "$QUERY/to", [new($"{to.Id}", $"Entity must be variant '{EntityVariantConstants.SI_EDU.Entity.Name}' or '{EntityVariantConstants.SI_EMAIL.Entity.Name}'.")]);
        }

        return errorBuilder;
    }

    public async Task<Result<AssignmentDto>> AddSelfRegisteredUserRole(Guid fromId, Guid toId, CancellationToken cancellationToken = default)
    {
        var (from, to) = await GetFromAndToEntities(fromId, toId, cancellationToken);
        ValidationProblemBuilder errorBuilder = default;

        errorBuilder = CheckFromAndToIsNotNull(from, to);

        if (errorBuilder.TryBuild(out var problem))
        {
            return problem;
        }

        Debug.Assert(from is not null);
        Debug.Assert(to is not null);

        // If from and to are different entities, this is a connection between an old SI and a new SI_EMAIL for self-registration, which is allowed.
        // If from and to are the same entity, this is a self-registration of a role to the user itself, which is also allowed for the new sub variants EDU and EMAIL.
        // Any other scenario is not valid for self-registration, so we check accordingly.
        if (from.Id != to.Id)
        {
            errorBuilder = CheckFromAndToIsValidConnectingOldSIToEmailSI(from, to);
        }
        else
        {
            errorBuilder = CheckFromAndToIsValidRegisterSelfIdentifiedRoleToUser(from, to);
        }

        if (errorBuilder.TryBuild(out problem))
        {
            return problem;
        }

        var existingAssignment = await dbContext.Assignments.FirstOrDefaultAsync(a => a.FromId == fromId && a.ToId == toId && a.RoleId == RoleConstants.SelfRegisteredUser, cancellationToken);
        if (existingAssignment is { })
        {
            return DtoMapper.Convert(existingAssignment);
        }

        var newAssignment = new Assignment()
        {
            FromId = from.Id,
            ToId = to.Id,
            RoleId = RoleConstants.SelfRegisteredUser,
        };

        dbContext.Assignments.Add(newAssignment);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pgsqlEx && pgsqlEx.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // This means another request created the same assignment after we checked for existing assignment but before we tried to create, so we can safely return the existing assignment
            var existingAssignmentAfterConflict = await dbContext.Assignments.FirstOrDefaultAsync(a => a.FromId == fromId && a.ToId == toId && a.RoleId == RoleConstants.SelfRegisteredUser, cancellationToken);
            if (existingAssignmentAfterConflict is { })
            {
                return DtoMapper.Convert(existingAssignmentAfterConflict);
            }

            // If we can't find the assignment that caused the unique violation, we rethrow the exception as something unexpected happened
            throw;
        }

        return DtoMapper.Convert(newAssignment);
    }
}

/// <summary>
/// Partial ConnectionService
/// </summary>
public partial class ConnectionService
{
    /// <inheritdoc />
    public async Task<IEnumerable<ConnectionDto>> GetConnectionsToOthers(
        Guid partyId,
        Guid? toId = null,
        Guid? roleId = null,
        Action<ConnectionOptions>? configureConnections = null,
        CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnections);
        var result = await dbContext.Connections.AsNoTracking()
            .IncludeExtendedEntities()
            .Include(t => t.Role)
            .WhereIf(options.FilterFromEntityTypes.Any(), c => options.FilterFromEntityTypes.Contains(c.From.TypeId))
            .WhereIf(options.FilterToEntityTypes.Any(), c => options.FilterToEntityTypes.Contains(c.To.TypeId))
            .Where(t => t.FromId == partyId)
            .WhereIf(toId.HasValue, t => t.ToId == toId!.Value)
            .WhereIf(roleId.HasValue, t => t.RoleId == roleId!.Value)
            .ToListAsync(cancellationToken);

        return ExtractRelationDtoToOthers(result, includeSubConnections: false);
    }

    /// <inheritdoc />
    public async Task<IEnumerable<ConnectionDto>> GetConnectionsFromOthers(
        Guid partyId,
        Guid? fromId = null,
        Guid? roleId = null,
        Action<ConnectionOptions>? configureConnections = null,
        CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnections);
        var result = await dbContext.Connections.AsNoTracking()
            .IncludeExtendedEntities()
            .Include(c => c.Role)
            .Where(t => t.ToId == partyId)
            .WhereIf(options.FilterFromEntityTypes.Any(), c => options.FilterFromEntityTypes.Contains(c.From.TypeId))
            .WhereIf(options.FilterToEntityTypes.Any(), c => options.FilterToEntityTypes.Contains(c.To.TypeId))
            .WhereIf(fromId.HasValue, t => t.FromId == fromId!.Value)
            .WhereIf(roleId.HasValue, t => t.RoleId == roleId!.Value)
            .ToListAsync(cancellationToken);

        return ExtractRelationDtoFromOthers(result, includeSubConnections: false);
    }

    /// <inheritdoc />
    public async Task<IEnumerable<PackagePermissionDto>> GetPackagePermissionsFromOthers(
        Guid partyId,
        Guid? fromId = null,
        Guid? packageId = null,
        Action<ConnectionOptions>? configureConnections = null,
        CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnections);
        var result = await dbContext.Connections
            .AsNoTracking()
            .IncludeExtendedEntities()
            .Include(t => t.Package)
            .Include(t => t.Via)
            .Include(t => t.ViaRole)
            .Include(t => t.Role)
            .Where(c => c.ToId == partyId)
            .WhereIf(options.FilterFromEntityTypes.Any(), c => options.FilterFromEntityTypes.Contains(c.From.TypeId))
            .WhereIf(options.FilterToEntityTypes.Any(), c => options.FilterToEntityTypes.Contains(c.To.TypeId))
            .WhereIf(fromId.HasValue, c => c.FromId == fromId!.Value)
            .WhereIf(packageId.HasValue, c => c.PackageId == packageId!.Value)
            .ToListAsync(cancellationToken);

        if (result is { } && result.Any() && result.Where(r => r.Package is { }) is var packages)
        {
            return packages.DistinctBy(t => t.Package.Id).Select(permission => new PackagePermissionDto()
            {
                Package = DtoMapper.ConvertCompactPackage(permission.Package),
                Permissions = packages.Where(t => t.Package.Id == permission.Package.Id).Select(DtoMapper.ConvertToPermission)
            });
        }

        return [];
    }

    /// <inheritdoc />
    public async Task<IEnumerable<PackagePermissionDto>> GetPackagePermissionsToOthers(
        Guid partyId,
        Guid? toId = null,
        Guid? packageId = null,
        Action<ConnectionOptions>? configureConnections = null,
        CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnections);
        var result = await dbContext.Connections
            .AsNoTracking()
            .IncludeExtendedEntities()
            .Include(t => t.Package)
            .Include(t => t.Via)
            .Include(t => t.ViaRole)
            .Include(t => t.Role)
            .Where(t => t.FromId == partyId)
            .WhereIf(options.FilterFromEntityTypes.Any(), c => options.FilterFromEntityTypes.Contains(c.From.TypeId))
            .WhereIf(options.FilterToEntityTypes.Any(), c => options.FilterToEntityTypes.Contains(c.To.TypeId))
            .WhereIf(toId.HasValue, t => t.ToId == toId!.Value)
            .WhereIf(packageId.HasValue, t => t.PackageId == packageId!.Value)
            .ToListAsync(cancellationToken);

        if (result is { } && result.Any() && result.Where(r => r.Package is { }) is var packages)
        {
            return packages.DistinctBy(t => t.Package.Id).Select(permission => new PackagePermissionDto()
            {
                Package = DtoMapper.ConvertCompactPackage(permission.Package),
                Permissions = packages.Where(t => t.Package.Id == permission.Package.Id).Select(DtoMapper.ConvertToPermission)
            });
        }

        return [];
    }

    /// <inheritdoc />
    public async Task<IEnumerable<ResourcePermissionDto>> GetResourcePermissionsFromOthers(
        Guid partyId,
        Guid? fromId = null,
        Guid? packageId = null,
        Guid? resourceId = null,
        Action<ConnectionOptions>? configureConnections = null,
        CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnections);
        var result = await dbContext.Connections
            .AsNoTracking()
            .IncludeExtendedEntities()
            .Include(t => t.Package)
            .Include(t => t.Role)
            .Include(t => t.Resource)
            .Where(t => t.ToId == partyId)
            .WhereIf(options.FilterFromEntityTypes.Any(), c => options.FilterFromEntityTypes.Contains(c.From.TypeId))
            .WhereIf(options.FilterToEntityTypes.Any(), c => options.FilterToEntityTypes.Contains(c.To.TypeId))
            .WhereIf(fromId.HasValue, t => t.FromId == fromId!.Value)
            .WhereIf(packageId.HasValue, t => t.PackageId == packageId!.Value)
            .WhereIf(resourceId.HasValue, t => t.ResourceId == resourceId!.Value)
            .ToListAsync(cancellationToken);

        if (result is { } && result.Any() && result.Where(r => r.Package is { }) is var packages)
        {
            return packages.DistinctBy(t => t.Resource.Id).Select(permission => new ResourcePermissionDto()
            {
                Resource = DtoMapper.Convert(permission.Resource),
                Permissions = packages.Where(t => t.Resource.Id == permission.Resource.Id).Select(DtoMapper.ConvertToPermission)
            });
        }

        return [];
    }

    /// <inheritdoc />
    public async Task<IEnumerable<ResourcePermissionDto>> GetResourcePermissionsToOthers(
        Guid partyId,
        Guid? toId = null,
        Guid? packageId = null,
        Guid? resourceId = null,
        Action<ConnectionOptions>? configureConnections = null,
        CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnections);
        var result = await dbContext.Connections
            .AsNoTracking()
            .IncludeExtendedEntities()
            .Include(t => t.Package)
            .Include(t => t.Resource)
            .Include(t => t.Role)
            .Where(t => t.FromId == partyId)
            .WhereIf(options.FilterFromEntityTypes.Any(), c => options.FilterFromEntityTypes.Contains(c.From.TypeId))
            .WhereIf(options.FilterToEntityTypes.Any(), c => options.FilterToEntityTypes.Contains(c.To.TypeId))
            .WhereIf(toId.HasValue, t => t.ToId == toId!.Value)
            .WhereIf(packageId.HasValue, t => t.PackageId == packageId!.Value)
            .WhereIf(resourceId.HasValue, t => t.ResourceId == resourceId!.Value)
            .ToListAsync(cancellationToken);

        if (result is { } && result.Any() && result.Where(r => r.Package is { }) is var packages)
        {
            return packages.DistinctBy(t => t.Resource.Id).Select(permission => new ResourcePermissionDto()
            {
                Resource = DtoMapper.Convert(permission.Resource),
                Permissions = packages.Where(t => t.Resource.Id == permission.Resource.Id).Select(DtoMapper.ConvertToPermission)
            });
        }

        return [];
    }

    /// <inheritdoc />
    public async Task<ResourceRightDto?> GetResourceRightsToOthers(Guid partyId, Guid toId, Guid resourceId, Action<ConnectionOptions>? configureConnection = null, string? languageCode = null, CancellationToken cancellationToken = default)
    {
        var result = await GetResourceRights(
           fromId: partyId,
           toId: toId,
           resourceId: resourceId,
           roleId: RoleConstants.Rightholder,
           includeClientDelegations: true,
           languageCode: languageCode,
           cancellationToken: cancellationToken
           );

        return result.FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task<ResourceRightDto?> GetResourceRightsFromOthers(Guid partyId, Guid fromId, Guid resourceId, Action<ConnectionOptions>? configureConnection = null, string? languageCode = null, CancellationToken cancellationToken = default)
    {
        var result = await GetResourceRights(
            fromId: fromId,
            toId: partyId,
            resourceId: resourceId,
            roleId: RoleConstants.Rightholder,
            includeClientDelegations: true,
            languageCode: languageCode,
            cancellationToken: cancellationToken
            );

        return result.FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task<InstanceRightDto?> GetInstanceRightsToOthers(Guid partyId, Guid toId, Guid resourceId, string instanceId, Action<ConnectionOptions>? configureConnection = null, string? languageCode = null, CancellationToken cancellationToken = default)
    {
        var result = await GetInstanceRights(
           fromId: partyId,
           toId: toId,
           resourceId: resourceId,
           instanceId: instanceId,
           roleId: RoleConstants.Rightholder,
           languageCode: languageCode,
           cancellationToken: cancellationToken
           );

        return result.FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task<InstanceRightDto?> GetInstanceRightsFromOthers(Guid partyId, Guid fromId, Guid resourceId, string instanceId, Action<ConnectionOptions>? configureConnection = null, string? languageCode = null, CancellationToken cancellationToken = default)
    {
        var result = await GetInstanceRights(
            fromId: fromId,
            toId: partyId,
            resourceId: resourceId,
            instanceId: instanceId,
            roleId: RoleConstants.Rightholder,
            languageCode: languageCode,
            cancellationToken: cancellationToken
            );

        return result.FirstOrDefault();
    }

    internal async Task<List<ResourceRightDto>> GetResourceRights(Guid? fromId, Guid? toId, Guid? resourceId, Guid? roleId, bool includeClientDelegations, string? languageCode = null, CancellationToken cancellationToken = default)
    {
        if (!fromId.HasValue && !toId.HasValue)
        {
            throw new ArgumentException("You need to specify from or to");
        }

        #region Data

        // Direct
        var direct = dbContext.AssignmentResources.AsNoTracking()
            .WhereIf(fromId.HasValue, t => t.Assignment.FromId == fromId!.Value)
            .WhereIf(toId.HasValue, t => t.Assignment.ToId == toId!.Value)
            .WhereIf(roleId.HasValue, t => t.Assignment.RoleId == roleId!.Value)
            .WhereIf(resourceId.HasValue, t => t.ResourceId == resourceId!.Value)
            .Select(t => new AssignmentResourceQueryResult()
            {
                Resource = t.Resource,
                From = t.Assignment.From,
                To = t.Assignment.To,
                Role = t.Assignment.Role,
                Via = null,
                ViaRole = null,
                PolicyPath = t.PolicyPath,
                PolicyVersion = t.PolicyVersion,
                Reason = AccessReasonFlag.Direct
            });

        // Hierarchy (Parent/Child)
        var childResult = dbContext.AssignmentResources.AsNoTracking()
            .WhereIf(roleId.HasValue, t => t.Assignment.RoleId == roleId!.Value)
            .WhereIf(resourceId.HasValue, t => t.ResourceId == resourceId!.Value)
            .Join(
                dbContext.Entities.AsNoTracking(),
                ar => ar.Assignment.FromId,
                c => c.ParentId,
                (ar, c) => new AssignmentResourceQueryResult
                {
                    Resource = ar.Resource,
                    From = c,
                    To = ar.Assignment.To,
                    Role = ar.Assignment.Role,
                    Via = ar.Assignment.From,
                    ViaRole = null,
                    PolicyPath = ar.PolicyPath,
                    PolicyVersion = ar.PolicyVersion
                })
            .WhereIf(fromId.HasValue, t => t.From.Id == fromId!.Value)
            .WhereIf(toId.HasValue, t => t.To.Id == toId!.Value)
            .Select(t => new AssignmentResourceQueryResult()
            {
                Resource = t.Resource,
                From = t.From,
                To = t.To,
                Role = t.Role,
                Via = t.Via,
                ViaRole = t.ViaRole,
                PolicyPath = t.PolicyPath,
                PolicyVersion = t.PolicyVersion,
                Reason = AccessReasonFlag.Parent
            });

        // KeyRole
        var keyRoleResult = dbContext.AssignmentResources.AsNoTracking()
           .WhereIf(roleId.HasValue, t => t.Assignment.RoleId == roleId!.Value)
           .WhereIf(resourceId.HasValue, t => t.ResourceId == resourceId!.Value)
           .Join(
               dbContext.Assignments.AsNoTracking().Where(t => t.Role.IsKeyRole),
               ar => ar.Assignment.ToId,
               c => c.FromId,
               (ar, c) => new AssignmentResourceQueryResult
               {
                   Resource = ar.Resource,
                   From = ar.Assignment.From,
                   To = c.To,
                   Role = ar.Assignment.Role,
                   Via = c.From,
                   ViaRole = c.Role,
                   PolicyPath = ar.PolicyPath,
                   PolicyVersion = ar.PolicyVersion
               })
           .WhereIf(fromId.HasValue, t => t.From.Id == fromId!.Value)
           .WhereIf(toId.HasValue, t => t.To.Id == toId!.Value)
           .Select(t => new AssignmentResourceQueryResult()
           {
               Resource = t.Resource,
               From = t.From,
               To = t.To,
               Role = t.Role,
               Via = t.Via,
               ViaRole = t.ViaRole,
               PolicyPath = t.PolicyPath,
               PolicyVersion = t.PolicyVersion,
               Reason = AccessReasonFlag.KeyRole
           });

        // KeyRole + Heirarchy
        var keyRoleSubUnit = dbContext.AssignmentResources.AsNoTracking()
            .WhereIf(roleId.HasValue, t => t.Assignment.RoleId == roleId!.Value)
            .WhereIf(resourceId.HasValue, t => t.ResourceId == resourceId!.Value)
            .Join(
                dbContext.Entities.AsNoTracking(),
                ar => ar.Assignment.FromId,
                e => e.ParentId,
                (ar, fromChild) => new { ar, fromChild }
            )
            .Join(
                dbContext.Assignments.AsNoTracking().Where(a => a.Role.IsKeyRole),
                x => x.ar.Assignment.ToId,
                kr => kr.FromId,
                (x, kr) => new AssignmentResourceQueryResult
                {
                    Resource = x.ar.Resource,
                    From = x.fromChild,
                    To = kr.To,
                    Role = x.ar.Assignment.Role,
                    Via = kr.From,
                    ViaRole = kr.Role,
                    PolicyPath = x.ar.PolicyPath,
                    PolicyVersion = x.ar.PolicyVersion
                }
            )
            .WhereIf(fromId.HasValue, t => t.From.Id == fromId!.Value)
            .WhereIf(toId.HasValue, t => t.To.Id == toId!.Value)
            .Select(t => new AssignmentResourceQueryResult()
            {
                Resource = t.Resource,
                From = t.From,
                To = t.To,
                Role = t.Role,
                Via = t.Via,
                ViaRole = t.ViaRole,
                PolicyPath = t.PolicyPath,
                PolicyVersion = t.PolicyVersion,
                Reason = AccessReasonFlag.Parent | AccessReasonFlag.KeyRole
            });

        // EF cannot translate a set operation over projections that mix entity references and null
        // constants in the Via/ViaRole members, so the branches run as separate queries. The same
        // right can surface from several branches, but each branch stamps a distinct Reason flag,
        // so the rows are never identical and duplicate elimination has nothing to remove.
        var res = await direct.ToListAsync(cancellationToken);
        res.AddRange(await childResult.ToListAsync(cancellationToken));
        res.AddRange(await keyRoleResult.Union(keyRoleSubUnit).ToListAsync(cancellationToken));

        // Client delegation. Only the read endpoints ask for these rows: holding a resource through a client
        // delegation must not confer authority to delegate it onward, so the delegation check callers leave
        // them out. The roleId filter is not applied to the branch because delegation rows carry the client
        // assignment's role (Accountant, BusinessManager, ...) rather than the role the read endpoints filter on.
        if (includeClientDelegations)
        {
            var clientDelegation = await dbContext.DelegationResources.AsNoTracking()
                .WhereIf(fromId.HasValue, t => t.Delegation.From.FromId == fromId!.Value)
                .WhereIf(toId.HasValue, t => t.Delegation.To.ToId == toId!.Value)
                .WhereIf(resourceId.HasValue, t => t.ResourceId == resourceId!.Value)
                .Select(t => new AssignmentResourceQueryResult()
                {
                    Resource = t.Resource,
                    From = t.Delegation.From.From,
                    To = t.Delegation.To.To,
                    Role = t.Delegation.From.Role,
                    Via = t.Delegation.Facilitator,
                    ViaRole = t.Delegation.To.Role,
                    PolicyPath = t.AssignmentResource.PolicyPath,
                    PolicyVersion = t.AssignmentResource.PolicyVersion,
                    Reason = AccessReasonFlag.ClientDelegation
                })
                .ToListAsync(cancellationToken);

            res.AddRange(clientDelegation);
        }

        #endregion

        var result = new List<ResourceRightDto>();

        foreach (var resource in res.Select(t => t.Resource).DistinctBy(t => t.Id))
        {
            var rightKeys = await contextRetrievalService.GetResourcePolicyV2(resource.RefId, languageCode ?? "nb", cancellationToken);

            var resourceRight = new ResourceRightDto()
            {
                Resource = DtoMapper.Convert(resource),
                Rights = new List<RightPermission>()
            };

            bool isApp = DelegationCheckHelper.IsAppResource(resource.RefId, out string? org, out string? app);
            var resourcePolicy = isApp ?
                await policyRetrievalPoint.GetPolicyAsync(org, app, cancellationToken) :
                await policyRetrievalPoint.GetPolicyAsync(resource.RefId, cancellationToken);

            var policyRights = resourcePolicy.Rules.SelectMany(t => DelegationCheckHelper.CalculateRightKeys(t, resource.RefId));

            foreach (var assignmentResource in res.Where(t => t.Resource.Id == resource.Id))
            {
                var policy = await policyRetrievalPoint.GetPolicyVersionAsync(assignmentResource.PolicyPath, assignmentResource.PolicyVersion, cancellationToken);
                var availableRights = policy.Rules.SelectMany(t => DelegationCheckHelper.CalculateRightKeys(t, assignmentResource.Resource.RefId));
                var validRights = policyRights.Intersect(availableRights); // Only valid actions

                foreach (var rightKey in validRights)
                {
                    var right = resourceRight.Rights.FirstOrDefault(t => t.Right.Key == rightKey);

                    if (right == null)
                    {
                        var rightKeyMetadata = rightKeys?.FirstOrDefault(r => r.Key == rightKey);
                        right = new RightPermission()
                        {
                            Right = new RightDto
                            {
                                Key = rightKey,
                                Name = rightKeyMetadata?.Name,
                                Resource = rightKeyMetadata?.Resource,
                                Action = rightKeyMetadata?.Action,
                            },
                            Reason = assignmentResource.Reason,
                            Permissions = new List<PermissionDto>(),
                        };
                        resourceRight.Rights.Add(right);
                    }
                    else
                    {
                        // A right key can be held through several paths at once. Keep every contributing reason
                        // so callers see all of them, not only the one that happened to be resolved first.
                        right.Reason = right.Reason | assignmentResource.Reason;
                    }

                    if (!right.Permissions.Any(p =>
                        p.From.Id == assignmentResource.From.Id &&
                        p.To.Id == assignmentResource.To.Id &&
                        p.Role.Id == assignmentResource.Role.Id &&
                        p.Via?.Id == assignmentResource.Via?.Id &&
                        p.ViaRole?.Id == assignmentResource.ViaRole?.Id &&
                        p.Reason == assignmentResource.Reason))
                    {
                        right.Permissions.Add(new PermissionDto()
                        {
                            From = DtoMapper.Convert(assignmentResource.From),
                            To = DtoMapper.Convert(assignmentResource.To),
                            Role = DtoMapper.ConvertCompactRole(assignmentResource.Role),
                            Via = DtoMapper.Convert(assignmentResource.Via),
                            ViaRole = DtoMapper.ConvertCompactRole(assignmentResource.ViaRole),
                            Reason = assignmentResource.Reason
                        });
                    }
                }
            }

            result.Add(resourceRight);
        }

        await result.Select(r => r.Resource).TranslateDistinctInPlaceAsync(translationService, languageCode);

        return result;
    }

    private async Task<List<InstanceRightDto>> GetInstanceRights(Guid? fromId, Guid? toId, Guid? resourceId, string? instanceId, Guid? roleId, string? languageCode = null, CancellationToken cancellationToken = default)
    {
        if (!fromId.HasValue && !toId.HasValue)
        {
            throw new ArgumentException("You need to specify from or to");
        }

        #region Data

        var baseQuery = dbContext.AssignmentInstances.AsNoTracking()
            .Include(t => t.Assignment)
            .ThenInclude(t => t.From)
            .Include(t => t.Assignment)
            .ThenInclude(t => t.To)
            .Include(t => t.Assignment)
            .ThenInclude(t => t.Role)
            .Include(t => t.Resource)
            .WhereIf(fromId.HasValue, t => t.Assignment.FromId == fromId!.Value)
            .WhereIf(toId.HasValue, t => t.Assignment.ToId == toId!.Value)
            .WhereIf(roleId.HasValue, t => t.Assignment.RoleId == roleId!.Value)
            .WhereIf(resourceId.HasValue, t => t.ResourceId == resourceId!.Value)
            .WhereIf(!string.IsNullOrEmpty(instanceId), t => t.InstanceId == instanceId);

        // Direct
        var direct = baseQuery
            .Select(t => new AssignmentInstanceQueryResult()
            {
                Resource = t.Resource,
                From = t.Assignment.From,
                To = t.Assignment.To,
                Role = t.Assignment.Role,
                Via = null,
                ViaRole = null,
                InstanceId = t.InstanceId,
                PolicyPath = t.PolicyPath,
                PolicyVersion = t.PolicyVersion,
                Reason = AccessReasonFlag.Direct
            });

        // KeyRole
        var keyRoleResult = dbContext.AssignmentInstances.AsNoTracking()
            .Include(t => t.Assignment)
            .ThenInclude(t => t.From)
            .Include(t => t.Assignment)
            .ThenInclude(t => t.To)
            .Include(t => t.Assignment)
            .ThenInclude(t => t.Role)
            .Include(t => t.Resource)
           .WhereIf(roleId.HasValue, t => t.Assignment.RoleId == roleId!.Value)
           .WhereIf(resourceId.HasValue, t => t.ResourceId == resourceId!.Value)
           .WhereIf(!string.IsNullOrEmpty(instanceId), t => t.InstanceId == instanceId)
           .Join(
               dbContext.Assignments.AsNoTracking()
                   .Include(a => a.From)
                   .Include(a => a.To)
                   .Include(a => a.Role)
                   .Where(t => t.Role.IsKeyRole),
               ai => ai.Assignment.ToId,
               c => c.FromId,
               (ai, c) => new AssignmentInstanceQueryResult
               {
                   Resource = ai.Resource,
                   From = ai.Assignment.From,
                   To = c.To,
                   Role = ai.Assignment.Role,
                   Via = c.From,
                   ViaRole = c.Role,
                   InstanceId = ai.InstanceId,
                   PolicyPath = ai.PolicyPath,
                   PolicyVersion = ai.PolicyVersion
               })
           .WhereIf(fromId.HasValue, t => t.From.Id == fromId!.Value)
           .WhereIf(toId.HasValue, t => t.To.Id == toId!.Value)
           .Select(t => new AssignmentInstanceQueryResult()
           {
               Resource = t.Resource,
               From = t.From,
               To = t.To,
               Role = t.Role,
               Via = t.Via,
               ViaRole = t.ViaRole,
               InstanceId = t.InstanceId,
               PolicyPath = t.PolicyPath,
               PolicyVersion = t.PolicyVersion,
               Reason = AccessReasonFlag.KeyRole
           });

        // Separate queries for the same reason as in GetResourceRights: the direct branch's null
        // Via/ViaRole constants cannot be part of a set operation with the key role branch's
        // entity references.
        var res = await direct.ToListAsync(cancellationToken);
        res.AddRange(await keyRoleResult.ToListAsync(cancellationToken));

        #endregion

        var result = new List<InstanceRightDto>();

        foreach (var resource in res.Select(t => t.Resource).DistinctBy(t => t.Id))
        {
            var rightKeys = await contextRetrievalService.GetResourcePolicyV2(resource.RefId, languageCode ?? "nb", cancellationToken);

            var instanceRight = new InstanceRightDto()
            {
                Resource = DtoMapper.Convert(resource),
                Instance = !string.IsNullOrEmpty(instanceId)
                    ? new InstanceDto { RefId = instanceId }
                    : null,
                Rights = new List<RightPermission>()
            };

            bool isApp = DelegationCheckHelper.IsAppResource(resource.RefId, out string? org, out string? app);
            var resourcePolicy = isApp ?
                await policyRetrievalPoint.GetPolicyAsync(org, app, cancellationToken) :
                await policyRetrievalPoint.GetPolicyAsync(resource.RefId, cancellationToken);

            var policyRights = resourcePolicy.Rules.SelectMany(t => DelegationCheckHelper.CalculateRightKeys(t, resource.RefId));

            foreach (var assignmentInstance in res.Where(t => t.Resource.Id == resource.Id))
            {
                var policy = await policyRetrievalPoint.GetPolicyVersionAsync(assignmentInstance.PolicyPath, assignmentInstance.PolicyVersion, cancellationToken);
                var availableRights = policy.Rules.SelectMany(t => DelegationCheckHelper.CalculateRightKeys(t, assignmentInstance.Resource.RefId));
                var validRights = policyRights.Intersect(availableRights);

                foreach (var rightKey in validRights)
                {
                    var right = instanceRight.Rights.FirstOrDefault(t => t.Right.Key == rightKey);

                    if (right == null)
                    {
                        var rightKeyMetadata = rightKeys?.FirstOrDefault(r => r.Key == rightKey);
                        right = new RightPermission()
                        {
                            Right = new RightDto
                            {
                                Key = rightKey,
                                Name = rightKeyMetadata?.Name,
                                Resource = rightKeyMetadata?.Resource,
                                Action = rightKeyMetadata?.Action,
                            },
                            Reason = assignmentInstance.Reason,
                            Permissions = new List<PermissionDto>(),
                        };
                        instanceRight.Rights.Add(right);
                    }
                    else
                    {
                        // A right key can be held through several paths at once. Keep every contributing reason
                        // so callers see all of them, not only the one that happened to be resolved first.
                        right.Reason = right.Reason | assignmentInstance.Reason;
                    }

                    if (!right.Permissions.Any(p =>
                        p.From.Id == assignmentInstance.From.Id &&
                        p.To.Id == assignmentInstance.To.Id &&
                        p.Role.Id == assignmentInstance.Role.Id &&
                        p.Via?.Id == assignmentInstance.Via?.Id &&
                        p.ViaRole?.Id == assignmentInstance.ViaRole?.Id &&
                        p.Reason == assignmentInstance.Reason))
                    {
                        right.Permissions.Add(new PermissionDto()
                        {
                            From = DtoMapper.Convert(assignmentInstance.From),
                            To = DtoMapper.Convert(assignmentInstance.To),
                            Role = DtoMapper.ConvertCompactRole(assignmentInstance.Role),
                            Via = DtoMapper.Convert(assignmentInstance.Via),
                            ViaRole = DtoMapper.ConvertCompactRole(assignmentInstance.ViaRole),
                            Reason = assignmentInstance.Reason
                        });
                    }
                }
            }

            result.Add(instanceRight);
        }

        await result.Select(r => r.Resource).TranslateDistinctInPlaceAsync(translationService, languageCode);

        return result;
    }

    /// <inheritdoc />
    public async Task<IEnumerable<SystemUserClientConnectionDto>> GetConnectionsToAgent(Guid viaId, Guid toId, Guid? fromId = null, CancellationToken cancellationToken = default)
    {
        var result = await dbContext.Connections
            .AsNoTracking()
            .IncludeExtendedEntities()
            .Include(t => t.Delegation)
            .Include(t => t.Role)
            .Include(t => t.Via)
            .ThenInclude(t => t.Type)
            .Include(t => t.Via)
            .ThenInclude(t => t.Variant)
            .Include(t => t.ViaRole)
            .Where(t => t.ToId == toId)
            .Where(t => t.ViaId == viaId)
            .WhereIf(fromId.HasValue, t => t.FromId == fromId!.Value)
            .ToListAsync(cancellationToken);

        return GetConnectionsAsSystemUserClientConnectionDto(result);
    }

    /// <inheritdoc />
    public async Task<Result<bool>> RemoveRoleAssignment(
        Guid partyId,
        Guid fromId,
        Guid toId,
        string roleCode,
        Action<ConnectionOptions>? configureConnections = null,
        CancellationToken cancellationToken = default)
    {
        var options = new ConnectionOptions(configureConnections);
        var (from, to) = await GetFromAndToEntities(fromId, toId, cancellationToken);
        var problem = ValidateWriteOpInput(from, to, options);
        if (problem is { })
        {
            return problem;
        }

        Debug.Assert(from is not null);
        Debug.Assert(to is not null);

        // Validate roleId if proveder is not Altinn 2 then the assignmnet is not alowed to be removed
        var role = await dbContext.Roles
            .AsNoTracking()
            .Where(r => r.Code == roleCode.ToLowerInvariant())
            .FirstOrDefaultAsync(cancellationToken);

        if (role == null)
        {
            return Problems.InvalidRoleCode;
        }

        if (role.ProviderId != ProviderConstants.Altinn2.Id)
        {
            return Problems.RoleAssignmentNotRevocable;
        }

        // Fetch assignment
        var existingAssignment = await dbContext.Assignments
            .AsNoTracking()
            .Where(e => e.FromId == from.Id)
            .Where(e => e.ToId == to.Id)
            .Where(e => e.RoleId == role.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (existingAssignment is null)
        {
            // Check if connection exists and return problem if connection is not a direct revocable
            var direction = partyId == fromId
            ? ConnectionQueryDirection.ToOthers
            : ConnectionQueryDirection.FromOthers;

            var filter = new ConnectionQueryFilter()
            {
                FromIds = [fromId],
                ToIds = [toId],
                EnrichEntities = false,
                IncludeSubConnections = true,
                IncludeKeyRole = true,
                IncludeMainUnitConnections = true,
                IncludeDelegation = false,
                IncludePackages = false,
                IncludeResources = false,
                EnrichPackageResources = false,
                ExcludeDeleted = false,
                RoleIds = [role.Id]
            };

            var connections = await connectionQuery.GetConnectionsAsync(filter, direction, cancellationToken);

            if (connections.Count == 0)
            {
                return false;
            }

            return Problems.RoleAssignmentNotRevocable;
        }

        // Remove and save revoked assignment
        dbContext.Remove(existingAssignment);

        var result = await dbContext.SaveChangesAsync(cancellationToken);
        return result > 0;
    }

    #region Mappers

    private IEnumerable<ConnectionDto> ExtractSubRelationDtoFromOthers(IEnumerable<Connection> res, Guid party)
    {
        return res.Where(t => t.Reason != "Direct" && t.ViaId == party).DistinctBy(t => t.FromId).Select(relation => new ConnectionDto()
        {
            Party = DtoMapper.Convert(relation.From),
            Roles = res.Where(t => t.FromId == relation.FromId).Select(t => DtoMapper.ConvertCompactRole(t.Role)).DistinctBy(t => t.Id).ToList(),
            Connections = new()
        });
    }

    private IEnumerable<ConnectionDto> ExtractRelationDtoToOthers(IEnumerable<Connection> res, bool includeSubConnections = false)
    {
        return res.Where(t => t.Reason == "Direct").DistinctBy(t => t.ToId).Select(relation => new ConnectionDto()
        {
            Party = DtoMapper.Convert(relation.To),
            Roles = res.Where(t => t.ToId == relation.ToId).Select(t => DtoMapper.ConvertCompactRole(t.Role)).DistinctBy(t => t.Id).ToList(),
            Connections = includeSubConnections ? ExtractSubRelationDtoToOthers(res, relation.ToId).ToList() : new()
        });
    }

    private IEnumerable<ConnectionDto> ExtractSubRelationDtoToOthers(IEnumerable<Connection> res, Guid party)
    {
        return res.Where(t => t.Reason != "Direct" && t.ViaId == party).DistinctBy(t => t.To.Id).Select(relation => new ConnectionDto()
        {
            Party = DtoMapper.Convert(relation.To),
            Roles = res.Where(t => t.ToId == relation.To.Id).Select(t => DtoMapper.ConvertCompactRole(t.Role)).DistinctBy(t => t.Id).ToList(),
            Connections = new()
        });
    }

    private IEnumerable<ConnectionDto> ExtractRelationDtoFromOthers(IEnumerable<Connection> res, bool includeSubConnections = false)
    {
        return res.DistinctBy(t => t.FromId).Select(relation => new ConnectionDto()
        {
            Party = DtoMapper.Convert(relation.From),
            Roles = res.Where(t => t.FromId == relation.FromId).Select(t => DtoMapper.ConvertCompactRole(t.Role)).DistinctBy(t => t.Id).ToList(),
            Connections = includeSubConnections ? ExtractSubRelationDtoFromOthers(res, relation.FromId).ToList() : new()
        });
    }

    private IEnumerable<SystemUserClientConnectionDto> GetConnectionsAsSystemUserClientConnectionDto(IEnumerable<Connection> res)
    {
        return res.DistinctBy(t => t.DelegationId).Select(connection => new SystemUserClientConnectionDto()
        {
            Id = connection.DelegationId ?? throw new InvalidOperationException("A client connection must have a delegation ID."),
            Delegation = connection.DelegationId.HasValue ? new SystemUserClientConnectionDto.ClientDelegation()
            {
                Id = connection.DelegationId.Value,
                FromId = connection.FromId,
                ToId = connection.ToId,
                FacilitatorId = connection.ViaId ?? Guid.Empty
            }
            : null,
            From = new SystemUserClientConnectionDto.Client()
            {
                Id = connection.From.Id,
                TypeId = connection.From.TypeId,
                VariantId = connection.From.VariantId,
                Name = connection.From.Name,
                RefId = connection.From.RefId,
                ParentId = connection.From.ParentId.HasValue ? connection.From.ParentId.Value : null
            },
            Role = new SystemUserClientConnectionDto.AgentRole()
            {
                Id = connection.Role.Id,
                Name = connection.Role.Name,
                Code = connection.Role.Code,
                Description = connection.Role.Description,
                IsKeyRole = connection.Role.IsKeyRole,
                Urn = connection.Role.Urn
            },
            To = new SystemUserClientConnectionDto.Agent()
            {
                Id = connection.To.Id,
                TypeId = connection.To.TypeId,
                VariantId = connection.To.VariantId,
                Name = connection.To.Name,
                RefId = connection.To.RefId,
                ParentId = connection.To.ParentId.HasValue ? connection.To.ParentId.Value : null
            },
            Facilitator = connection.ViaId.HasValue ? new SystemUserClientConnectionDto.ServiceProvider()
            {
                Id = connection.Via.Id,
                TypeId = connection.Via.TypeId,
                VariantId = connection.Via.VariantId,
                Name = connection.Via.Name,
                RefId = connection.Via.RefId,
                ParentId = connection.Via.ParentId.HasValue ? connection.Via.ParentId.Value : null
            }
            : null,
            FacilitatorRole = connection.ViaRoleId.HasValue ? new SystemUserClientConnectionDto.ServiceProviderRole()
            {
                Id = connection.ViaRole.Id,
                Name = connection.ViaRole.Name,
                Code = connection.ViaRole.Code,
                Description = connection.ViaRole.Description,
                IsKeyRole = connection.ViaRole.IsKeyRole,
                Urn = connection.ViaRole.Urn
            }
            : null
        });
    }
    #endregion
}

/// <summary>
/// Configures Logic for Connection Services
/// </summary>
public sealed class ConnectionOptions
{
    internal ConnectionOptions(Action<ConnectionOptions>? configureConnectionService)
    {
        if (configureConnectionService is { })
        {
            configureConnectionService(this);
        }
    }

    public IEnumerable<Guid> AllowedWriteFromEntityTypes { get; set; } = [];

    public IEnumerable<Guid> AllowedWriteToEntityTypes { get; set; } = [];

    public IEnumerable<Guid> AllowedReadFromEntityTypes { get; set; } = [];

    public IEnumerable<Guid> AllowedReadToEntityTypes { get; set; } = [];

    public IEnumerable<Guid> FilterToEntityTypes { get; set; } = [];

    public IEnumerable<Guid> FilterFromEntityTypes { get; set; } = [];
}

internal class AssignmentResourceQueryResult
{
    internal required Resource Resource { get; set; }

    internal required Entity From { get; set; }

    internal required Entity To { get; set; }

    internal Entity? Via { get; set; }

    internal Role? ViaRole { get; set; }

    internal required Role Role { get; set; }

    internal string? PolicyPath { get; set; }

    internal string? PolicyVersion { get; set; }

    internal AccessReasonFlag Reason { get; set; }
}

internal class AssignmentInstanceQueryResult
{
    internal required Resource Resource { get; set; }

    internal required Entity From { get; set; }

    internal required Entity To { get; set; }

    internal Entity? Via { get; set; }

    internal Role? ViaRole { get; set; }

    internal required Role Role { get; set; }

    internal required string InstanceId { get; set; }

    internal string? PolicyPath { get; set; }

    internal string? PolicyVersion { get; set; }

    internal AccessReasonFlag Reason { get; set; }
}
