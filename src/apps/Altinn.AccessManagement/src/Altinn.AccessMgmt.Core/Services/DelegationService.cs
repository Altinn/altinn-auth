using System.Diagnostics;
using Altinn.AccessManagement.Core.Errors;
using Altinn.AccessMgmt.Core.Models;
using Altinn.AccessMgmt.Core.Services.Contracts;
using Altinn.AccessMgmt.Core.Utils;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Contexts;
using Altinn.AccessMgmt.PersistenceEF.Extensions;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.Authorization.Api.Contracts.AccessManagement;
using Altinn.Authorization.ProblemDetails;
using Microsoft.EntityFrameworkCore;

namespace Altinn.AccessMgmt.Core.Services;

/// <inheritdoc/>
public class DelegationService(AppDbContext db, IAssignmentService assignmentService, IRoleService roleService, IPackageService packageService, IEntityService entityService) : IDelegationService
{
    /// <inheritdoc/>
    public async Task<IEnumerable<Delegation>> GetDelegations(Guid fromId, Guid toId, CancellationToken cancellationToken = default)
    {
        return await db.Delegations.AsNoTracking()
            .Include(t => t.From)
            .Include(t => t.To)
            .Where(t => t.From.FromId == fromId)
            .Where(t => t.To.ToId == toId)
            .ToListAsync();
    }

    /// <inheritdoc/>
    public async Task<Delegation> CreateDelgation(Guid userId, Guid fromAssignmentId, Guid toAssignmentId, CancellationToken cancellationToken)
    {
        var fromAssignment = await assignmentService.GetAssignment(fromAssignmentId, cancellationToken)
            ?? throw new KeyNotFoundException($"Assignment '{fromAssignmentId}' not found.");
        var toAssignment = await assignmentService.GetAssignment(toAssignmentId, cancellationToken)
            ?? throw new KeyNotFoundException($"Assignment '{toAssignmentId}' not found.");

        // Sjekk om from og to deler en felles entitet
        if (fromAssignment.ToId != toAssignment.FromId)
        {
            throw new InvalidOperationException("Assignments are not connected. FromAssignment.ToId != ToAssignment.FromId");
        }

        /* TODO: Future Sjekk om bruker er Tilgangsstyrer */
        var delegation = new Delegation()
        {
            FromId = fromAssignmentId,
            ToId = toAssignmentId
        };

        await db.Delegations.AddAsync(delegation, cancellationToken);
        var result = await db.SaveChangesAsync(cancellationToken);

        if (result == 0)
        {
            throw new InvalidOperationException("Failed to create delegation");
        }

        return await db.Delegations.AsNoTracking().SingleAsync(t => t.Id == delegation.Id, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Delegation?> GetDelegation(Guid id, CancellationToken cancellationToken = default)
    {
        return await db.Delegations.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> AddPackageToDelegation(Guid userId, Guid delegationId, Guid packageId, CancellationToken cancellationToken = default)
    {
        /* 
        [X] Check if user is DelegationAdmin on ViaId 
        [X] Check if assignment has the package
        [X] Check if the assignment role has the package
        [X] Check i Pacakge is Delegable
        */

        var package = await packageService.GetPackage(packageId)
            ?? throw new KeyNotFoundException($"Package '{packageId}' not found.");
        if (!package.IsDelegable)
        {
            return false;
        }

        var delegation = await GetDelegation(delegationId, cancellationToken)
            ?? throw new KeyNotFoundException($"Delegation '{delegationId}' not found.");
        var fromAssignment = await assignmentService.GetAssignment(delegation.FromId, cancellationToken)
            ?? throw new KeyNotFoundException($"Assignment '{delegation.FromId}' not found.");
        var assignmentPackages = await assignmentService.GetPackagesForAssignment(fromAssignment.Id, cancellationToken);
        var rolePackages = await roleService.GetRolePackages(fromAssignment.RoleId, variantId: null, includeResources: false, cancellationToken: cancellationToken);

        if (assignmentPackages.Count(t => t.AssignmentPackageId == packageId) == 0 && rolePackages.Count(t => t.Id == packageId) == 0)
        {
            throw new InvalidOperationException($"The source assignment does not have the package '{package.Name}'");
        }

        db.DelegationPackages.Add(new DelegationPackage()
        {
            DelegationId = delegationId,
            PackageId = packageId
        });

        var result = await db.SaveChangesAsync(cancellationToken);

        return result > 0;
    }

    /// <inheritdoc/>
    public async Task<Result<List<CreateDelegationResponseDto>>> CreateClientDelegation(CreateSystemDelegationRequestDto request, Guid facilitatorPartyId, CancellationToken cancellationToken)
    {
        // Find Facilitator
        var facilitator = await entityService.GetEntity(facilitatorPartyId, cancellationToken) ?? throw new KeyNotFoundException($"Party not found '{facilitatorPartyId}' for facilitator");

        // Validate the whole request before writing anything, so an invalid request leaves no agent, assignment or delegation behind.
        // The errors carry ids and codes only, not party names.
        ValidationProblemBuilder errors = default;

        var client = await entityService.GetEntity(request.ClientId, cancellationToken);
        if (client is null)
        {
            errors.Add(ValidationErrors.EntityNotExists, "/clientId", [new($"{request.ClientId}", "entity do not exist.")]);
        }

        var existingAgent = await entityService.GetEntity(request.AgentId, cancellationToken);
        if (existingAgent is not null && (existingAgent.TypeId != EntityTypeConstants.SystemUser.Id || existingAgent.VariantId != EntityVariantConstants.AgentSystem.Id))
        {
            errors.Add(ValidationErrors.DisallowedEntityType, "/agentId", [new($"{request.AgentId}", "entity is not an agent system user.")]);
        }

        // Only Altinn 3 roles can be assigned to the agent here; GetOrCreateAssignment throws for any other role
        // unless the assignment already exists.
        var agentRole = await db.Roles.AsNoTracking().FirstOrDefaultAsync(t => t.Code == request.AgentRole, cancellationToken);
        if (agentRole is null)
        {
            errors.Add(ValidationErrors.RoleNotExists, "/agentRole", [new($"{request.AgentRole}", "role does not exist.")]);
        }
        else if (agentRole.ProviderId != ProviderConstants.Altinn3.Id
            && (existingAgent is null || await assignmentService.GetAssignment(facilitator.Id, existingAgent.Id, agentRole.Id, cancellationToken) is null))
        {
            errors.Add(ValidationErrors.InvalidRole, "/agentRole", [new($"{request.AgentRole}", "role cannot be assigned to the agent.")]);
        }

        // The contracts project has no nullable annotations, so explicit nulls pass model binding and are checked here.
        // RolePackages defaults to [], but an explicit null overrides the default.
        var rolePackages = request.RolePackages ?? [];
        if (rolePackages.Count == 0)
        {
            errors.Add(ValidationErrors.Required, "/rolePackages");
        }

        var clientAssignments = new Dictionary<string, (RoleDto? Role, Assignment? Assignment, IEnumerable<AssignmentOrRolePackageAccess> Packages)>();
        var packagesToDelegate = new List<(Assignment ClientAssignment, PackageDto Package, AssignmentOrRolePackageAccess ClientPackage)>();
        for (var i = 0; i < rolePackages.Count; i++)
        {
            var rolePackage = rolePackages[i];
            if (rolePackage is null)
            {
                errors.Add(ValidationErrors.Required, $"/rolePackages[{i}]");
                continue;
            }

            PackageDto? package = null;
            if (string.IsNullOrEmpty(rolePackage.PackageUrn))
            {
                errors.Add(ValidationErrors.Required, $"/rolePackages[{i}]/packageUrn");
            }
            else
            {
                package = await packageService.GetPackageByUrnValue(rolePackage.PackageUrn, cancellationToken);
                if (package is null)
                {
                    errors.Add(ValidationErrors.InvalidPackage, $"/rolePackages[{i}]/packageUrn", [new($"{rolePackage.PackageUrn}", "Package does not exist.")]);
                }
            }

            if (string.IsNullOrEmpty(rolePackage.RoleIdentifier))
            {
                errors.Add(ValidationErrors.Required, $"/rolePackages[{i}]/roleIdentifier");
                continue;
            }

            if (client is null)
            {
                continue;
            }

            if (!clientAssignments.TryGetValue(rolePackage.RoleIdentifier, out var clientAssignment))
            {
                var clientRole = (await roleService.GetByCode(rolePackage.RoleIdentifier, cancellationToken)).FirstOrDefault();
                var assignment = clientRole is null ? null : await assignmentService.GetAssignment(client.Id, facilitator.Id, clientRole.Id, cancellationToken);
                var packages = assignment is null ? [] : await assignmentService.GetPackagesForAssignment(assignment.Id, cancellationToken);
                clientAssignment = (clientRole, assignment, packages);
                clientAssignments.Add(rolePackage.RoleIdentifier, clientAssignment);
            }

            if (clientAssignment.Role is null)
            {
                errors.Add(ValidationErrors.RoleNotExists, $"/rolePackages[{i}]/roleIdentifier", [new($"{rolePackage.RoleIdentifier}", "role does not exist.")]);
                continue;
            }

            if (clientAssignment.Assignment is null)
            {
                errors.Add(ValidationErrors.MissingAssignment, $"/rolePackages[{i}]/roleIdentifier", [new($"{rolePackage.RoleIdentifier}", $"Role is not assigned to '{facilitator.Id}' from '{client.Id}'.")]);
                continue;
            }

            if (package is null)
            {
                continue;
            }

            // TODO: Add "&& t.CanAssign" when data is ready
            var clientPackage = clientAssignment.Packages.FirstOrDefault(t => t.PackageId == package.Id);
            if (clientPackage is null)
            {
                errors.Add(ValidationErrors.InvalidPackage, $"/rolePackages[{i}]/packageUrn", [new($"{package.Urn}", $"Package is not available through the role assignment to '{facilitator.Id}' from '{client.Id}'.")]);
                continue;
            }

            packagesToDelegate.Add((clientAssignment.Assignment, package, clientPackage));
        }

        if (errors.TryBuild(out var problem))
        {
            return problem;
        }

        Debug.Assert(agentRole is not null);

        // Create Delegation and DelegationPackage(s)
        var delegations = await CreateClientDelegations(request, facilitator, agentRole, packagesToDelegate, cancellationToken);

        // Map to DTO and return
        return DtoMapper.Convert(delegations).ToList();
    }

    /// <inheritdoc />
    public async Task<int> RevokeImportedClientDelegation(ImportClientDelegationRequestDto request, AuditValues audit, bool onlyRemoveA2Packages = true, CancellationToken cancellationToken = default)
    {
        // Find Client
        var client = await entityService.GetEntity(request.ClientId, cancellationToken) ?? throw new KeyNotFoundException($"Party not found '{request.ClientId}' for client");

        Entity? facilitator = null;
        if (request.Facilitator.HasValue)
        {
            // Find Facilitator
            facilitator = await entityService.GetEntity(request.Facilitator.Value, cancellationToken) ?? throw new KeyNotFoundException($"Party not found '{request.Facilitator.Value}' for facilitator");

            // Delete Delegation
            return await RevokeImportedClientDelegations(request, client, facilitator, audit, onlyRemoveA2Packages, cancellationToken);
        }
        else
        {
            List<Assignment> assignments = await assignmentService.GetFacilitatorAssignments(client.Id, request.RolePackages.First().RoleIdentifier);
            int count = 0;
            foreach (Assignment assignment in assignments)
            {
                facilitator = await entityService.GetEntity(assignment.ToId, cancellationToken);
                if (facilitator != null)
                {
                    count += await RevokeImportedClientDelegations(request, client, facilitator, audit, onlyRemoveA2Packages, cancellationToken);
                }
            }

            return count;
        }
    }

    private async Task<int> RevokeImportedClientDelegations(ImportClientDelegationRequestDto request, Entity client, Entity facilitator, AuditValues audit, bool onlyRemoveA2Packages = true, CancellationToken cancellationToken = default)
    {
        int packagesRevoked = 0;

        // Find Agent Role
        var agentRole = await db.Roles.AsNoTracking().FirstOrDefaultAsync(t => string.Equals(t.Code.ToLower(), request.AgentRole.ToLower()), cancellationToken) ?? throw new KeyNotFoundException($"Role not found '{request.AgentRole}'");

        // Verify Delegation Packages
        Dictionary<string, List<PackageDto>> rolepacks = await VerifyDelegationPackages(request);

        foreach (var rp in rolepacks)
        {
            // Find ClientPartyId Role
            var clientRole = (await roleService.GetByCode(rp.Key)).First();
            if (clientRole == null)
            {
                return 0;
            }

            // Find ClientAssignment
            var clientAssignment = await assignmentService.GetAssignment(client.Id, facilitator.Id, clientRole.Id, cancellationToken);
            if (clientAssignment == null)
            {
                return 0;
            }

            var clientPackages = await assignmentService.GetPackagesForAssignment(clientAssignment.Id);

            var agent = await entityService.GetEntity(request.AgentId, cancellationToken) ?? throw new KeyNotFoundException($"Could not find party '{request.AgentId}'");
            var agentAssignment = await assignmentService.GetAssignment(facilitator.Id, agent.Id, agentRole.Id, cancellationToken);
            if (agentAssignment == null)
            {
                return 0;
            }

            var delegation = await db.Delegations.Where(t => t.FromId == clientAssignment.Id && t.ToId == agentAssignment.Id && t.FacilitatorId == facilitator.Id).FirstOrDefaultAsync(cancellationToken: cancellationToken);

            if (delegation != null)
            {
                foreach (var package in rp.Value)
                {
                    // TODO: Add "&& t.CanAssign" when data is ready
                    if (!clientPackages.Any(t => t.PackageId == package.Id))
                    {
                        continue;
                    }

                    // Revoke DelegationPackage
                    var revoked = await RevokeDelegationPackage(delegation.Id, package.Id, audit, onlyRemoveA2Packages, cancellationToken);

                    if (revoked)
                    {
                        packagesRevoked++;
                    }
                }

                // if no packages left remove delegation
                var remainingPackages = await db.DelegationPackages.AsNoTracking().Where(t => t.DelegationId == delegation.Id).ToListAsync(cancellationToken);
                if (remainingPackages.Count == 0)
                {
                    db.Delegations.Remove(delegation);
                    await db.SaveChangesAsync(audit, cancellationToken);
                }
            }

            if (!onlyRemoveA2Packages || agentAssignment.Audit_ChangedBySystem == SystemEntityConstants.Altinn2RoleImportSystem.Id)
            {
                await assignmentService.DeleteAssignment(agentAssignment.Id, false, audit, cancellationToken);
            }
        }

        return packagesRevoked;
    }

    private async Task<bool> RevokeDelegationPackage(Guid delegationId, Guid packageId, AuditValues audit, bool onlyRemoveA2, CancellationToken cancellationToken = default)
    {
        DelegationPackage? delegationPackage = null;

        delegationPackage = await db.DelegationPackages
            .AsTracking()
            .Where(t => t.DelegationId == delegationId && t.PackageId == packageId)
            .Where(t => !onlyRemoveA2 || t.Audit_ChangedBySystem == SystemEntityConstants.Altinn2RoleImportSystem.Id) // Remove only A2 packages if flag is set
            .FirstOrDefaultAsync(cancellationToken);

        if (delegationPackage != null)
        {
            db.DelegationPackages.Remove(delegationPackage);
            var result = await db.SaveChangesAsync(audit, cancellationToken);

            return result > 0;
        }
        else
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<CreateDelegationResponseDto>> ImportClientDelegation(ImportClientDelegationRequestDto request, AuditValues audit, CancellationToken cancellationToken)
    {
        // Find Facilitator
        var facilitatorId = request.Facilitator ?? throw new ArgumentException("A facilitator is required to import client delegations.", nameof(request));
        var facilitator = await entityService.GetEntity(facilitatorId, cancellationToken) ?? throw new KeyNotFoundException($"Party not found '{facilitatorId}' for facilitator");

        // Find Client
        var client = await entityService.GetEntity(request.ClientId, cancellationToken) ?? throw new KeyNotFoundException($"Party not found '{request.ClientId}' for client");

        // Create Delegation and DelegationPackage(s)
        var delegations = await ImportClientDelegations(request, client, facilitator, audit, cancellationToken);

        // Map to DTO and return
        return DtoMapper.Convert(delegations);
    }

    private async Task<IEnumerable<Delegation>> ImportClientDelegations(ImportClientDelegationRequestDto request, Entity client, Entity facilitator, AuditValues audit, CancellationToken cancellationToken = default)
    {
        var result = new List<Delegation>();

        // Find Agent Role
        var agentRole = await db.Roles.AsNoTracking().FirstOrDefaultAsync(t => t.Code == request.AgentRole, cancellationToken) ?? throw new KeyNotFoundException($"Role not found '{request.AgentRole}'");

        // Verify Delegation Packages
        Dictionary<string, List<PackageDto>> rolepacks = await VerifyDelegationPackages(request);

        Assignment? agentAssignment = null;
        foreach (var rp in rolepacks)
        {
            // Find ClientPartyId Role
            var clientRole = (await roleService.GetByCode(rp.Key)).FirstOrDefault() ?? throw new KeyNotFoundException($"Role not found '{rp.Key}'");

            // Find ClientAssignment
            var clientAssignment = await assignmentService.GetAssignment(client.Id, facilitator.Id, clientRole.Id, cancellationToken) ?? throw new KeyNotFoundException($"Could not find client assignment '{client.Name}' - {clientRole.Code} - {facilitator.Name}");
            var clientPackages = await assignmentService.GetPackagesForAssignment(clientAssignment.Id);

            Delegation? delegation = null;
            foreach (var package in rp.Value)
            {
                // TODO: Add "&& t.CanAssign" when data is ready
                var clientPackage = clientPackages.FirstOrDefault(t => t.PackageId == package.Id);
                if (clientPackage == null)
                {
                    throw new InvalidOperationException($"Party does not have the package '{package.Urn}'");
                }

                if (delegation == null)
                {
                    if (agentAssignment == null)
                    {
                        // Find Agent Entity
                        var agent = await entityService.GetEntity(request.AgentId, cancellationToken) ?? throw new KeyNotFoundException($"Could not find party '{request.AgentId}'");

                        // Find or Create Agent Assignment
                        agentAssignment = await GetOrCreateAssignment(facilitator, agent, agentRole, audit, cancellationToken) ?? throw new InvalidOperationException($"Could not find or create assignment '{facilitator.Name}' - {agentRole.Code} - {agent.Name}");
                    }

                    // Find or Create Delegation
                    delegation = await GetOrCreateDelegation(clientAssignment, agentAssignment, facilitator, audit, cancellationToken) ?? throw new InvalidOperationException($"Could not find or create delegation '{client.Name}' - {facilitator.Name} - {agentAssignment.Id}");
                }

                // Find AssignmentPackageId or RolePackageId
                Guid? assignmentPackageId = clientPackage.AssignmentPackageId;
                Guid? rolePackageId = clientPackage.RolePackageId;

                // Find or Create DelegationPackage
                var delegationPackage = await GetOrCreateDelegationPackage(delegation.Id, package.Id, assignmentPackageId, rolePackageId, audit, cancellationToken);
                if (delegationPackage == null)
                {
                    throw new InvalidOperationException("Unable to add package to delegation");
                }
            }

            Debug.Assert(delegation is not null);
            result.Add(delegation);
        }

        return result;
    }

    /// <inheritdoc/>
    public async Task<ProblemInstance?> DeleteDelegation(Guid delegationId, CancellationToken cancellationToken)
    {
        ValidationProblemBuilder errors = default;

        var existingDelegation = await GetDelegation(delegationId, cancellationToken: cancellationToken);
        if (existingDelegation == null)
        {
            return null;
        }

        db.Delegations.Remove(existingDelegation);
        var result = await db.SaveChangesAsync(cancellationToken);

        if (result == 0)
        {
            errors.Add(ValidationErrors.UnableToCompleteOperation, "$QUERY/delegationId");
        }

        return null;
    }

    private async Task<IEnumerable<Delegation>> CreateClientDelegations(CreateSystemDelegationRequestDto request, Entity facilitator, Role agentRole, List<(Assignment ClientAssignment, PackageDto Package, AssignmentOrRolePackageAccess ClientPackage)> packagesToDelegate, CancellationToken cancellationToken = default)
    {
        var result = new List<Delegation>();
        if (packagesToDelegate.Count == 0)
        {
            return result;
        }

        // The helpers below save one row at a time; one transaction keeps a failure part-way from leaving an agent,
        // an agent assignment or half a delegation behind.
        var currentTransaction = db.Database.CurrentTransaction is not null;
        await using var transaction = currentTransaction ? null : await db.Database.BeginTransactionAsync(cancellationToken);

        // Find or Create Agent Entity
        var agent = await entityService.GetOrCreateEntity(request.AgentId, request.AgentName, request.AgentId.ToString(), EntityTypeConstants.SystemUser.Entity.Name, EntityVariantConstants.AgentSystem.Entity.Name, cancellationToken) ?? throw new InvalidOperationException($"Could not find or create party '{request.AgentId}' for agent");

        // Find or Create Agent Assignment
        var agentAssignment = await GetOrCreateAssignment(facilitator, agent, agentRole, cancellationToken: cancellationToken) ?? throw new InvalidOperationException($"Could not find or create assignment '{facilitator.Name}' - {agentRole.Code} - {agent.Name}");

        foreach (var packages in packagesToDelegate.GroupBy(t => t.ClientAssignment.Id))
        {
            // Find or Create Delegation
            var clientAssignment = packages.First().ClientAssignment;
            var delegation = await GetOrCreateDelegation(clientAssignment, agentAssignment, facilitator, cancellationToken: cancellationToken) ?? throw new InvalidOperationException($"Could not find or create delegation '{clientAssignment.Id}' - {facilitator.Name} - {agentAssignment.Id}");

            foreach (var (_, package, clientPackage) in packages)
            {
                // Find or Create DelegationPackage
                var delegationPackage = await GetOrCreateDelegationPackage(delegation.Id, package.Id, clientPackage.AssignmentPackageId, clientPackage.RolePackageId, cancellationToken: cancellationToken);
                if (delegationPackage == null)
                {
                    throw new InvalidOperationException("Unable to add package to delegation");
                }
            }

            Debug.Assert(delegation is not null);
            result.Add(delegation);
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return result;
    }

    private async Task<Dictionary<string, List<PackageDto>>> VerifyDelegationPackages(ImportClientDelegationRequestDto request)
    {
        var rolepacks = new Dictionary<string, List<PackageDto>>();
        foreach (var role in request.RolePackages.Select(t => t.RoleIdentifier).Distinct())
        {
            rolepacks.Add(role, new List<PackageDto>());
            foreach (var packageUrn in request.RolePackages.Where(t => t.RoleIdentifier == role).Select(t => t.PackageUrn))
            {
                var package = await packageService.GetPackageByUrnValue(packageUrn);
                if (package == null)
                {
                    throw new KeyNotFoundException($"Package not found '{packageUrn}'");
                }

                rolepacks[role].Add(package);
            }
        }

        return rolepacks;
    }

    private async Task<DelegationPackage?> GetOrCreateDelegationPackage(Guid delegationId, Guid packageId, Guid? assignmentPackageId, Guid? rolePackageId, AuditValues? audit = null, CancellationToken cancellationToken = default)
    {
        var delegationPackage = await db.DelegationPackages
        .AsNoTracking()
        .Where(t => t.DelegationId == delegationId && t.PackageId == packageId)
        .WhereIf(assignmentPackageId.HasValue, t => t.AssignmentPackageId == assignmentPackageId!.Value)
        .WhereIf(rolePackageId.HasValue, t => t.RolePackageId == rolePackageId!.Value)
        .FirstOrDefaultAsync(cancellationToken);

        if (delegationPackage == null)
        {
            await db.DelegationPackages.AddAsync(
                new DelegationPackage()
                {
                    DelegationId = delegationId,
                    PackageId = packageId,
                    AssignmentPackageId = assignmentPackageId.HasValue ? assignmentPackageId.Value : null,
                    RolePackageId = rolePackageId.HasValue ? rolePackageId.Value : null,
                    Audit_ValidFrom = audit?.ValidFrom ?? DateTime.UtcNow
                },
                cancellationToken
            );

            if (audit == null)
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            else
            {
                await db.SaveChangesAsync(audit, cancellationToken);
            }

            return await db.DelegationPackages
            .AsNoTracking()
            .Where(t => t.DelegationId == delegationId && t.PackageId == packageId)
            .WhereIf(assignmentPackageId.HasValue, t => t.AssignmentPackageId == assignmentPackageId!.Value)
            .WhereIf(rolePackageId.HasValue, t => t.RolePackageId == rolePackageId!.Value)
            .FirstOrDefaultAsync(cancellationToken);
        }
        else
        {
            return delegationPackage;
        }
    }

    private async Task<Delegation?> GetOrCreateDelegation(Assignment from, Assignment to, Entity facilitator, AuditValues? audit = null, CancellationToken cancellationToken = default)
    {
        var delegation = await db.Delegations
        .AsNoTracking()
        .Include(t => t.From)
        .Where(t => t.FromId == from.Id && t.ToId == to.Id && t.FacilitatorId == facilitator.Id)
        .FirstOrDefaultAsync(cancellationToken);

        if (delegation == null)
        {
            await db.Delegations.AddAsync(
                new Delegation()
                {
                    FromId = from.Id,
                    ToId = to.Id,
                    FacilitatorId = facilitator.Id,
                    Audit_ValidFrom = audit?.ValidFrom ?? DateTimeOffset.UtcNow
                },
                cancellationToken
            );

            if (audit == null)
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            else
            {
                await db.SaveChangesAsync(audit, cancellationToken);
            }

            return await db.Delegations
            .AsNoTracking()
            .Include(t => t.From)
            .Where(t => t.FromId == from.Id && t.ToId == to.Id && t.FacilitatorId == facilitator.Id)
            .FirstOrDefaultAsync(cancellationToken);
        }
        else
        {
            return delegation;
        }
    }

    private async Task<Assignment> GetOrCreateAssignment(Entity from, Entity to, Role role, AuditValues? audit = null, CancellationToken cancellationToken = default)
    {
        var clientAssignment = await assignmentService.GetAssignment(from.Id, to.Id, role.Id, cancellationToken);

        if (clientAssignment != null)
        {
            return clientAssignment;
        }
        else
        {
            var roleProvider = await db.Providers.AsNoTracking().FirstOrDefaultAsync(t => t.Id == role.ProviderId, cancellationToken)
                ?? throw new InvalidOperationException($"Provider '{role.ProviderId}' not found for role '{role.Code}'.");

            // Get system from token
            if (roleProvider.Code != "sys-altinn3")
            {
                throw new InvalidOperationException($"You cannot create assignment with the role '{role.Name}' ({role.Code})");
            }

            return await assignmentService.GetOrCreateAssignment(from.Id, to.Id, role.Id, audit, cancellationToken);
        }
    }
}
