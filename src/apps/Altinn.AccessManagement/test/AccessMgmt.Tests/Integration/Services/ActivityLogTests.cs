using Altinn.AccessManagement.TestUtils.Fixtures;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Contexts;
using Altinn.AccessMgmt.PersistenceEF.Data;
using Altinn.AccessMgmt.PersistenceEF.Extensions;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.AccessMgmt.PersistenceEF.Queries;
using Altinn.AccessMgmt.PersistenceEF.Utils;
using Altinn.Authorization.Api.Contracts.AccessManagement.ActivityLog;
using Altinn.Authorization.Api.Contracts.AccessManagement.Request;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Altinn.AccessManagement.Tests.Integration.Services;

/// <summary>
/// Exercises the database triggers that populate dbo.activitylog, and the
/// <see cref="ActivityLogQuery"/> on top of it. Every test creates its own rows and asserts
/// only on those, so the tests are independent of other data in the shared database.
/// </summary>
[IntegrationTest]
public class ActivityLogTests : IClassFixture<EfDatabaseFixture>, IAsyncLifetime
{
    private static readonly AuditValues Seeder = new(SystemEntityConstants.StaticDataIngest, SystemEntityConstants.StaticDataIngest);

    private readonly EfDatabaseFixture _fixture;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly AppDbContext _db;
    private readonly ActivityLogNameResolver _names;
    private readonly ActivityLogQuery _query;

    public ActivityLogTests(EfDatabaseFixture fixture)
    {
        _fixture = fixture;

        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(fixture.Db.Admin.ToString())
            .Options;

        _db = new AppDbContext(_options);
        _names = new ActivityLogNameResolver(_db, new MemoryCache(new MemoryCacheOptions()));
        _query = new ActivityLogQuery(_db, _names);
    }

    /// <inheritdoc />
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static Entity NewOrganization(string name) => new()
    {
        Id = Guid.CreateVersion7(),
        Name = name,
        RefId = $"activitylog-test-{Guid.NewGuid():N}",
        TypeId = EntityTypeConstants.Organization,
        VariantId = EntityVariantConstants.AS,
    };

    private async Task<(Entity From, Entity To, Assignment Assignment)> SeedAssignment()
    {
        var from = NewOrganization("Aktivitetslogg Fra AS");
        var to = NewOrganization("Aktivitetslogg Til AS");
        var assignment = new Assignment { Id = Guid.CreateVersion7(), FromId = from.Id, ToId = to.Id, RoleId = RoleConstants.Rightholder };

        _db.Entities.AddRange(from, to);
        _db.Assignments.Add(assignment);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        return (from, to, assignment);
    }

    private async Task<ActivityLog> SingleEvent(Guid itemId, ActivityLogTrigger trigger)
    {
        return Assert.Single(await _db.ActivityLogs.AsNoTracking()
            .Where(t => t.ItemId == itemId && t.Trigger == trigger)
            .ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DbLevelCascadeDelete_ResolvesParentSnapshotsFromHistory()
    {
        var (from, to, assignment) = await SeedAssignment();
        var package = await _db.Packages.AsNoTracking().OrderBy(p => p.Id).FirstAsync(TestContext.Current.CancellationToken);

        var assignmentPackage = new AssignmentPackage { Id = Guid.CreateVersion7(), AssignmentId = assignment.Id, PackageId = package.Id };
        _db.AssignmentPackages.Add(assignmentPackage);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        // Delete via raw SQL so the package is removed by the database's FK cascade, not by
        // EF's client-side cascade — the parent's history row then only exists because the
        // activity log delete triggers are deferred to commit.
        await using (var transaction = await _db.Database.BeginTransactionAsync(TestContext.Current.CancellationToken))
        {
            await _db.Database.ExecuteSqlAsync(
                $"""
                CREATE TEMP TABLE IF NOT EXISTS session_audit_context (
                    changed_by UUID,
                    changed_by_system UUID,
                    change_operation_id TEXT
                ) ON COMMIT DROP;
                TRUNCATE session_audit_context;
                INSERT INTO session_audit_context (changed_by, changed_by_system, change_operation_id)
                VALUES ({(Guid)SystemEntityConstants.StaticDataIngest}, {(Guid)SystemEntityConstants.StaticDataIngest}, {Guid.CreateVersion7().ToString()});
                """,
                TestContext.Current.CancellationToken);

            await _db.Database.ExecuteSqlAsync(
                $"DELETE FROM dbo.assignment WHERE id = {assignment.Id};",
                TestContext.Current.CancellationToken);

            await transaction.CommitAsync(TestContext.Current.CancellationToken);
        }

        var packageDeleted = await SingleEvent(assignmentPackage.Id, ActivityLogTrigger.Deleted);
        Assert.Equal(from.Id, packageDeleted.FromId);
        Assert.Equal(from.Name, packageDeleted.FromName);
        Assert.Equal(to.Id, packageDeleted.ToId);
        Assert.Equal((Guid)RoleConstants.Rightholder, packageDeleted.RoleId);
        Assert.Equal(package.Id, packageDeleted.PackageId);

        var assignmentDeleted = await SingleEvent(assignment.Id, ActivityLogTrigger.Deleted);
        Assert.Equal(from.Id, assignmentDeleted.FromId);
        Assert.Equal(to.Id, assignmentDeleted.ToId);
    }

    [Fact]
    public async Task AssignmentInsert_WritesCreatedEventWithNameSnapshots()
    {
        var (from, to, assignment) = await SeedAssignment();

        var entry = await SingleEvent(assignment.Id, ActivityLogTrigger.Created);

        Assert.Equal(ActivityLogType.Assignment, entry.Type);
        Assert.Null(entry.Subtype);
        Assert.Equal(from.Id, entry.FromId);
        Assert.Equal(from.Name, entry.FromName);
        Assert.Equal(to.Id, entry.ToId);
        Assert.Equal(to.Name, entry.ToName);
        Assert.Equal((Guid)RoleConstants.Rightholder, entry.RoleId);
        Assert.Equal((Guid)SystemEntityConstants.StaticDataIngest, entry.ById);
        Assert.Equal((Guid)SystemEntityConstants.StaticDataIngest, entry.SourceId);
        Assert.False(string.IsNullOrEmpty(entry.OperationId));
        Assert.Null(entry.ParentId);
    }

    [Fact]
    public async Task AssignmentPackageInsertAndDelete_WritesEventsWithPackageSnapshot()
    {
        var (from, to, assignment) = await SeedAssignment();
        var package = await _db.Packages.AsNoTracking().OrderBy(p => p.Id).FirstAsync(TestContext.Current.CancellationToken);

        var assignmentPackage = new AssignmentPackage { Id = Guid.CreateVersion7(), AssignmentId = assignment.Id, PackageId = package.Id };
        _db.AssignmentPackages.Add(assignmentPackage);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var created = await SingleEvent(assignmentPackage.Id, ActivityLogTrigger.Created);
        Assert.Equal(ActivityLogType.Assignment, created.Type);
        Assert.Equal(ActivityLogSubtype.Package, created.Subtype);
        Assert.Equal(assignment.Id, created.ParentId);
        Assert.Equal(package.Id, created.PackageId);
        Assert.Equal(from.Name, created.FromName);
        Assert.Equal(to.Name, created.ToName);

        _db.AssignmentPackages.Remove(assignmentPackage);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var deleted = await SingleEvent(assignmentPackage.Id, ActivityLogTrigger.Deleted);
        Assert.Equal(package.Id, deleted.PackageId);
        Assert.Equal((Guid)SystemEntityConstants.StaticDataIngest, deleted.ById);
        Assert.Equal(assignment.Id, deleted.ParentId);
    }

    [Fact]
    public async Task DelegationInsert_ResolvesPartiesAndRolesThroughAssignments()
    {
        var client = NewOrganization("Aktivitetslogg Klient AS");
        var facilitator = NewOrganization("Aktivitetslogg Fasilitator AS");
        var agent = NewOrganization("Aktivitetslogg Agent AS");

        var clientAssignment = new Assignment { Id = Guid.CreateVersion7(), FromId = client.Id, ToId = facilitator.Id, RoleId = RoleConstants.Rightholder };
        var agentAssignment = new Assignment { Id = Guid.CreateVersion7(), FromId = facilitator.Id, ToId = agent.Id, RoleId = RoleConstants.Agent };
        var delegation = new Delegation { Id = Guid.CreateVersion7(), FromId = clientAssignment.Id, ToId = agentAssignment.Id, FacilitatorId = facilitator.Id };

        _db.Entities.AddRange(client, facilitator, agent);
        _db.Assignments.AddRange(clientAssignment, agentAssignment);
        _db.Delegations.Add(delegation);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var entry = await SingleEvent(delegation.Id, ActivityLogTrigger.Created);

        Assert.Equal(ActivityLogType.Delegation, entry.Type);
        Assert.Equal(client.Id, entry.FromId);
        Assert.Equal(client.Name, entry.FromName);
        Assert.Equal(agent.Id, entry.ToId);
        Assert.Equal(agent.Name, entry.ToName);
        Assert.Equal(facilitator.Id, entry.ViaId);
        Assert.Equal(facilitator.Name, entry.ViaName);
        Assert.Equal((Guid)RoleConstants.Rightholder, entry.RoleId);
        Assert.Equal((Guid)RoleConstants.Agent, entry.ViaRoleId);
    }

    [Fact]
    public async Task CascadeDeleteOfEntity_WritesDeletedEventsWithResolvedNames()
    {
        var client = NewOrganization("Aktivitetslogg Kaskade Klient AS");
        var facilitator = NewOrganization("Aktivitetslogg Kaskade Fasilitator AS");
        var agent = NewOrganization("Aktivitetslogg Kaskade Agent AS");

        var clientAssignment = new Assignment { Id = Guid.CreateVersion7(), FromId = client.Id, ToId = facilitator.Id, RoleId = RoleConstants.Rightholder };
        var agentAssignment = new Assignment { Id = Guid.CreateVersion7(), FromId = facilitator.Id, ToId = agent.Id, RoleId = RoleConstants.Agent };
        var delegation = new Delegation { Id = Guid.CreateVersion7(), FromId = clientAssignment.Id, ToId = agentAssignment.Id, FacilitatorId = facilitator.Id };
        var package = await _db.Packages.AsNoTracking().OrderBy(p => p.Id).FirstAsync(TestContext.Current.CancellationToken);
        var delegationPackage = new DelegationPackage { Id = Guid.CreateVersion7(), DelegationId = delegation.Id, PackageId = package.Id };

        _db.Entities.AddRange(client, facilitator, agent);
        _db.Assignments.AddRange(clientAssignment, agentAssignment);
        _db.Delegations.Add(delegation);
        _db.DelegationPackages.Add(delegationPackage);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        // Deleting the facilitator cascades through both assignments, the delegation and its
        // package; the triggers must still resolve every name via the history fallback.
        _db.Entities.Remove(await _db.Entities.FirstAsync(e => e.Id == facilitator.Id, TestContext.Current.CancellationToken));
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var delegationDeleted = await SingleEvent(delegation.Id, ActivityLogTrigger.Deleted);
        Assert.Equal(client.Name, delegationDeleted.FromName);
        Assert.Equal(agent.Name, delegationDeleted.ToName);
        Assert.Equal(facilitator.Name, delegationDeleted.ViaName);
        Assert.Equal((Guid)SystemEntityConstants.StaticDataIngest, delegationDeleted.ById);

        var packageDeleted = await SingleEvent(delegationPackage.Id, ActivityLogTrigger.Deleted);
        Assert.Equal(ActivityLogSubtype.Package, packageDeleted.Subtype);
        Assert.Equal(package.Id, packageDeleted.PackageId);
        Assert.Equal(facilitator.Name, packageDeleted.ViaName);

        var assignmentDeleted = await SingleEvent(clientAssignment.Id, ActivityLogTrigger.Deleted);
        Assert.Equal(client.Name, assignmentDeleted.FromName);
        Assert.Equal(facilitator.Name, assignmentDeleted.ToName);
    }

    [Fact]
    public async Task RequestStatusUpdate_WritesUpdatedEventWithPreviousStatus()
    {
        var (from, to, _) = await SeedAssignment();
        var package = await _db.Packages.AsNoTracking().OrderBy(p => p.Id).FirstAsync(TestContext.Current.CancellationToken);

        var request = new RequestAssignment { Id = Guid.CreateVersion7(), FromId = from.Id, ToId = to.Id, RoleId = RoleConstants.Rightholder, ById = from.Id };
        var requestPackage = new RequestAssignmentPackage { Id = Guid.CreateVersion7(), AssignmentId = request.Id, PackageId = package.Id, Status = RequestStatusV2.Pending };
        _db.RequestAssignments.Add(request);
        _db.RequestAssignmentPackages.Add(requestPackage);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var created = await SingleEvent(requestPackage.Id, ActivityLogTrigger.Created);
        Assert.Equal(ActivityLogType.Request, created.Type);
        Assert.Equal(RequestStatusV2.Pending, created.Status);
        Assert.Equal(request.Id, created.ParentId);
        Assert.Contains("requestedById", created.Details);

        var tracked = await _db.RequestAssignmentPackages.FirstAsync(t => t.Id == requestPackage.Id, TestContext.Current.CancellationToken);
        tracked.Status = RequestStatusV2.Approved;
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var updated = await SingleEvent(requestPackage.Id, ActivityLogTrigger.Updated);
        Assert.Equal(RequestStatusV2.Approved, updated.Status);
        Assert.Contains("previousStatus", updated.Details);
        Assert.Equal(from.Name, updated.FromName);
        Assert.Equal(to.Name, updated.ToName);
    }

    [Fact]
    public async Task RequestResourceRightKeysUpdate_WritesRightsChangedEventWithBothKeyLists()
    {
        var (from, to, _) = await SeedAssignment();

        var resourceType = new ResourceType { Id = Guid.CreateVersion7(), Name = $"activitylog-rt-{Guid.NewGuid():N}" };
        var resource = new Resource
        {
            Id = Guid.CreateVersion7(),
            Name = "Aktivitetslogg Forespurt Ressurs",
            RefId = $"activitylog-resource-{Guid.NewGuid():N}",
            Description = "Test resource for activity log",
            TypeId = resourceType.Id,
            ProviderId = ProviderConstants.Altinn3,
        };
        _db.Set<ResourceType>().Add(resourceType);
        _db.Set<Resource>().Add(resource);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var request = new RequestAssignment { Id = Guid.CreateVersion7(), FromId = from.Id, ToId = to.Id, RoleId = RoleConstants.Rightholder, ById = from.Id };
        var requestResource = new RequestAssignmentResource
        {
            Id = Guid.CreateVersion7(),
            AssignmentId = request.Id,
            ResourceId = resource.Id,
            Action = "rightkeys-test",
            Status = RequestStatusV2.Pending,
            RequestedRightKeys = null,
        };
        _db.RequestAssignments.Add(request);
        _db.RequestAssignmentResources.Add(requestResource);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        // Changing the keys while the status stays Pending gives one RightsChanged row per change:
        // first from null (the whole resource) to specific rights, then to other rights.
        var tracked = await _db.RequestAssignmentResources.FirstAsync(t => t.Id == requestResource.Id, TestContext.Current.CancellationToken);
        tracked.RequestedRightKeys = ["key-read"];
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        tracked.RequestedRightKeys = ["key-read", "key-write"];
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var changes = await _db.ActivityLogs.AsNoTracking()
            .Where(t => t.ItemId == requestResource.Id && t.Trigger == ActivityLogTrigger.RightsChanged)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, changes.Count);
        Assert.All(changes, changed =>
        {
            Assert.Equal(ActivityLogType.Request, changed.Type);
            Assert.Equal(ActivityLogSubtype.Resource, changed.Subtype);
            Assert.Equal(RequestStatusV2.Pending, changed.Status);
            Assert.Equal(request.Id, changed.ParentId);
            Assert.Equal(resource.Id, changed.ResourceId);
            Assert.Contains("\"action\": \"rightkeys-test\"", changed.Details);
            Assert.DoesNotContain("previousStatus", changed.Details);
        });

        // The previous null is kept as an explicit JSON null, not left out.
        var fromWholeResource = Assert.Single(changes, e => e.Details!.Contains("\"requestedRightKeys\": [\"key-read\"]"));
        Assert.Contains("\"previousRequestedRightKeys\": null", fromWholeResource.Details);

        var toMoreRights = Assert.Single(changes, e => e.Details!.Contains("\"requestedRightKeys\": [\"key-read\", \"key-write\"]"));
        Assert.Contains("\"previousRequestedRightKeys\": [\"key-read\"]", toMoreRights.Details);

        // Writing the same keys again fires no trigger. Raw SQL, since EF sends no UPDATE for an unchanged value.
        await using (var transaction = await _db.Database.BeginTransactionAsync(TestContext.Current.CancellationToken))
        {
            await _db.Database.ExecuteSqlAsync(
                $"""
                SELECT set_config('app.changed_by', {((Guid)SystemEntityConstants.StaticDataIngest).ToString()}, true),
                    set_config('app.changed_by_system', {((Guid)SystemEntityConstants.StaticDataIngest).ToString()}, true),
                    set_config('app.change_operation_id', {Guid.CreateVersion7().ToString()}, true);
                UPDATE dbo.requestassignmentresource SET requestedrightkeys = ARRAY['key-read', 'key-write'] WHERE id = {requestResource.Id};
                """,
                TestContext.Current.CancellationToken);

            await transaction.CommitAsync(TestContext.Current.CancellationToken);
        }

        // A status change is still logged as Updated only, with the details it had before.
        tracked = await _db.RequestAssignmentResources.FirstAsync(t => t.Id == requestResource.Id, TestContext.Current.CancellationToken);
        tracked.Status = RequestStatusV2.Approved;
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var updated = await SingleEvent(requestResource.Id, ActivityLogTrigger.Updated);
        Assert.Equal(RequestStatusV2.Approved, updated.Status);
        Assert.Contains("previousStatus", updated.Details);
        Assert.DoesNotContain("requestedRightKeys", updated.Details);

        var events = await _db.ActivityLogs.AsNoTracking()
            .Where(t => t.ItemId == requestResource.Id)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(4, events.Count);
    }

    [Fact]
    public async Task AssignmentResourceUpdate_PolicyChangesProduceNoEvent()
    {
        var (_, _, assignment) = await SeedAssignment();

        var resourceType = new ResourceType { Id = Guid.CreateVersion7(), Name = $"activitylog-rt-{Guid.NewGuid():N}" };
        var resource = new Resource
        {
            Id = Guid.CreateVersion7(),
            Name = "Aktivitetslogg Ressurs",
            RefId = $"activitylog-resource-{Guid.NewGuid():N}",
            Description = "Test resource for activity log",
            TypeId = resourceType.Id,
            ProviderId = ProviderConstants.Altinn3,
        };
        var assignmentResource = new AssignmentResource { Id = Guid.CreateVersion7(), AssignmentId = assignment.Id, ResourceId = resource.Id };

        _db.Set<ResourceType>().Add(resourceType);
        _db.Set<Resource>().Add(resource);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);
        _db.AssignmentResources.Add(assignmentResource);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var created = await SingleEvent(assignmentResource.Id, ActivityLogTrigger.Created);
        Assert.Equal(ActivityLogSubtype.Resource, created.Subtype);
        Assert.Equal(resource.Id, created.ResourceId);

        var tracked = await _db.AssignmentResources.FirstAsync(t => t.Id == assignmentResource.Id, TestContext.Current.CancellationToken);
        tracked.PolicyPath = "activitylog/test/path";
        tracked.PolicyVersion = "2";
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var events = await _db.ActivityLogs.AsNoTracking()
            .Where(t => t.ItemId == assignmentResource.Id)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Single(events);
    }

    [Fact]
    public async Task AssignmentInstanceReparent_WritesUpdatedEventWithPreviousAssignment()
    {
        var (from, to, assignment) = await SeedAssignment();
        var secondAssignment = new Assignment { Id = Guid.CreateVersion7(), FromId = from.Id, ToId = to.Id, RoleId = RoleConstants.Agent };
        _db.Assignments.Add(secondAssignment);

        var resourceType = new ResourceType { Id = Guid.CreateVersion7(), Name = $"activitylog-rt-{Guid.NewGuid():N}" };
        var resource = new Resource
        {
            Id = Guid.CreateVersion7(),
            Name = "Aktivitetslogg Instansressurs",
            RefId = $"activitylog-resource-{Guid.NewGuid():N}",
            Description = "Test resource for activity log",
            TypeId = resourceType.Id,
            ProviderId = ProviderConstants.Altinn3,
        };
        _db.Set<ResourceType>().Add(resourceType);
        _db.Set<Resource>().Add(resource);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var instance = new AssignmentInstance
        {
            Id = Guid.CreateVersion7(),
            AssignmentId = assignment.Id,
            ResourceId = resource.Id,
            InstanceId = $"urn:altinn:instance-id:{Guid.NewGuid():N}",
        };
        _db.AssignmentInstances.Add(instance);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var created = await SingleEvent(instance.Id, ActivityLogTrigger.Created);
        Assert.Equal(ActivityLogSubtype.Instance, created.Subtype);
        Assert.Equal(instance.InstanceId, created.InstanceId);
        Assert.Equal(assignment.Id, created.ParentId);

        var tracked = await _db.AssignmentInstances.FirstAsync(t => t.Id == instance.Id, TestContext.Current.CancellationToken);
        tracked.AssignmentId = secondAssignment.Id;
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var updated = await SingleEvent(instance.Id, ActivityLogTrigger.Updated);
        Assert.Equal(secondAssignment.Id, updated.ParentId);
        Assert.Contains(assignment.Id.ToString(), updated.Details);
    }

    [Fact]
    public async Task UpdatesThatChangeNothingLogged_ProduceNoEvent()
    {
        // The update triggers have no WHEN condition, so they fire on every update and the
        // functions must filter. One update per table that touches only columns that are not logged.
        var (from, to, assignment) = await SeedAssignment();
        var package = await _db.Packages.AsNoTracking().OrderBy(p => p.Id).FirstAsync(TestContext.Current.CancellationToken);

        var resourceType = new ResourceType { Id = Guid.CreateVersion7(), Name = $"activitylog-rt-{Guid.NewGuid():N}" };
        var resource = new Resource
        {
            Id = Guid.CreateVersion7(),
            Name = "Aktivitetslogg Ulogget Ressurs",
            RefId = $"activitylog-resource-{Guid.NewGuid():N}",
            Description = "Test resource for activity log",
            TypeId = resourceType.Id,
            ProviderId = ProviderConstants.Altinn3,
        };
        _db.Set<ResourceType>().Add(resourceType);
        _db.Set<Resource>().Add(resource);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var instance = new AssignmentInstance
        {
            Id = Guid.CreateVersion7(),
            AssignmentId = assignment.Id,
            ResourceId = resource.Id,
            InstanceId = $"urn:altinn:instance-id:{Guid.NewGuid():N}",
        };
        var request = new RequestAssignment { Id = Guid.CreateVersion7(), FromId = from.Id, ToId = to.Id, RoleId = RoleConstants.Rightholder, ById = from.Id };
        var requestPackage = new RequestAssignmentPackage { Id = Guid.CreateVersion7(), AssignmentId = request.Id, PackageId = package.Id, Status = RequestStatusV2.Pending };
        var requestResource = new RequestAssignmentResource
        {
            Id = Guid.CreateVersion7(),
            AssignmentId = request.Id,
            ResourceId = resource.Id,
            Action = "read",
            Status = RequestStatusV2.Pending,
            RequestedRightKeys = ["key-read"],
        };
        _db.AssignmentInstances.Add(instance);
        _db.RequestAssignments.Add(request);
        _db.RequestAssignmentPackages.Add(requestPackage);
        _db.RequestAssignmentResources.Add(requestResource);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        instance.PolicyVersion = "2";
        requestResource.Action = "write";
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        // A request package has no column besides its status to change. Raw SQL, since EF sends no UPDATE for an unchanged value.
        await using (var transaction = await _db.Database.BeginTransactionAsync(TestContext.Current.CancellationToken))
        {
            await _db.Database.ExecuteSqlAsync(
                $"""
                SELECT set_config('app.changed_by', {((Guid)SystemEntityConstants.StaticDataIngest).ToString()}, true),
                    set_config('app.changed_by_system', {((Guid)SystemEntityConstants.StaticDataIngest).ToString()}, true),
                    set_config('app.change_operation_id', {Guid.CreateVersion7().ToString()}, true);
                UPDATE dbo.requestassignmentpackage SET status = status WHERE id = {requestPackage.Id};
                """,
                TestContext.Current.CancellationToken);

            await transaction.CommitAsync(TestContext.Current.CancellationToken);
        }

        // The updates reached the database, and each row still has only its Created event.
        Assert.Equal("2", await _db.AssignmentInstances.AsNoTracking().Where(t => t.Id == instance.Id).Select(t => t.PolicyVersion).SingleAsync(TestContext.Current.CancellationToken));
        Assert.Equal("write", await _db.RequestAssignmentResources.AsNoTracking().Where(t => t.Id == requestResource.Id).Select(t => t.Action).SingleAsync(TestContext.Current.CancellationToken));

        var itemIds = new[] { instance.Id, requestPackage.Id, requestResource.Id };
        var events = await _db.ActivityLogs.AsNoTracking()
            .Where(t => itemIds.Contains(t.ItemId))
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(3, events.Count);
        Assert.All(events, e => Assert.Equal(ActivityLogTrigger.Created, e.Trigger));
    }

    [Fact]
    public async Task ActivityLogTriggers_ExistForEveryScriptAndHaveNoCondition()
    {
        // tgqual holds a trigger's WHEN condition. A trigger is created only if it does not exist,
        // so one with a condition could never follow a change to ActivityLogTriggerScripts.
        var triggers = await _db.Database
            .SqlQuery<string>($"""
                SELECT t.tgname || CASE WHEN t.tgqual IS NULL THEN '' ELSE ' WHEN' END AS "Value"
                FROM pg_trigger t
                JOIN pg_class c ON c.oid = t.tgrelid
                JOIN pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = 'dbo' AND NOT t.tgisinternal AND left(t.tgname, 12) = 'activitylog_'
                """)
            .ToListAsync(TestContext.Current.CancellationToken);

        var expected = ActivityLogTriggerScripts.Tables
            .SelectMany(table => new[] { "insert", "update", "delete" }
                .Select(op => $"activitylog_{table}_{op}_trg")
                .Where(name => ActivityLogTriggerScripts.ForTable("dbo", table).Any(script => script.Contains(name))))
            .Order()
            .ToList();

        Assert.Equal(23, expected.Count);
        Assert.Equal(expected, triggers.Order());
    }

    [Fact]
    public async Task ActivityLogQuery_FiltersOnInvolvedPartyAndPaginatesWithoutOverlap()
    {
        var (from, to, assignment) = await SeedAssignment();
        var package = await _db.Packages.AsNoTracking().OrderBy(p => p.Id).FirstAsync(TestContext.Current.CancellationToken);

        for (var i = 0; i < 5; i++)
        {
            var assignmentPackage = new AssignmentPackage { Id = Guid.CreateVersion7(), AssignmentId = assignment.Id, PackageId = package.Id };
            _db.AssignmentPackages.Add(assignmentPackage);
            await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);
            _db.AssignmentPackages.Remove(assignmentPackage);
            await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);
        }

        var filter = new ActivityLogQueryFilter { InvolvedIds = [from.Id] };

        var all = await _query.GetAsync(filter, 100, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(11, all.Items.Count);
        Assert.False(all.HasMore);
        Assert.All(all.Items, t => Assert.True(t.FromId == from.Id || t.ToId == from.Id || t.ViaId == from.Id));

        var page1 = await _query.GetAsync(filter, 4, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(4, page1.Items.Count);
        Assert.True(page1.HasMore);

        var page2 = await _query.GetAsync(filter, 4, 1, TestContext.Current.CancellationToken);
        Assert.Equal(4, page2.Items.Count);
        Assert.True(page2.HasMore);
        Assert.Empty(page1.Items.Select(t => t.Id).Intersect(page2.Items.Select(t => t.Id)));

        var page3 = await _query.GetAsync(filter, 4, 2, TestContext.Current.CancellationToken);
        Assert.Equal(3, page3.Items.Count);
        Assert.False(page3.HasMore);
        Assert.Empty(page3.Items.Select(t => t.Id).Intersect(page1.Items.Concat(page2.Items).Select(t => t.Id)));

        var deletesOnly = await _query.GetAsync(
            filter with { Triggers = [ActivityLogTrigger.Deleted], Subtypes = [ActivityLogSubtype.Package] },
            100,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(5, deletesOnly.Items.Count);
    }

    [Fact]
    public async Task ActivityTypeCatalog_IsIngestedIntoTable()
    {
        var rows = await _db.ActivityTypes.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ActivityTypeConstants.AllEntities().Count, rows.Count);
        Assert.All(ActivityTypeConstants.AllEntities(), definition =>
        {
            var row = Assert.Single(rows, r => r.Id == definition.Id);
            Assert.Equal(definition.Entity.Name, row.Name);
            Assert.Equal((definition.Entity.Type, definition.Entity.Subtype, definition.Entity.Trigger, definition.Entity.Status), (row.Type, row.Subtype, row.Trigger, row.Status));
        });
    }

    [Fact]
    public async Task ActivityLogQuery_FiltersOnActivityTypeKeysAsWholeConjunctions()
    {
        var (from, _, assignment) = await SeedAssignment();
        var package = await _db.Packages.AsNoTracking().OrderBy(p => p.Id).FirstAsync(TestContext.Current.CancellationToken);

        var assignmentPackage = new AssignmentPackage { Id = Guid.CreateVersion7(), AssignmentId = assignment.Id, PackageId = package.Id };
        _db.AssignmentPackages.Add(assignmentPackage);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);
        _db.AssignmentPackages.Remove(assignmentPackage);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var filter = new ActivityLogQueryFilter { InvolvedIds = [from.Id] };

        var packageCreatedKey = new ActivityTypeKey(ActivityLogType.Assignment, ActivityLogSubtype.Package, ActivityLogTrigger.Created, null);
        var assignmentDeletedKey = new ActivityTypeKey(ActivityLogType.Assignment, null, ActivityLogTrigger.Deleted, null);

        var single = await _query.GetAsync(
            filter with { ActivityTypeKeys = [packageCreatedKey] },
            100,
            cancellationToken: TestContext.Current.CancellationToken);
        var packageCreated = Assert.Single(single.Items);
        Assert.Equal(assignmentPackage.Id, packageCreated.ItemId);

        // Two keys OR whole conjunctions: package-created plus assignment-deleted must not
        // leak the cross-combinations (assignment-created, package-deleted).
        var both = await _query.GetAsync(
            filter with { ActivityTypeKeys = [packageCreatedKey, assignmentDeletedKey] },
            100,
            cancellationToken: TestContext.Current.CancellationToken);
        var match = Assert.Single(both.Items);
        Assert.Equal(assignmentPackage.Id, match.ItemId);
        Assert.Equal(ActivityLogTrigger.Created, match.Trigger);
    }

    [Fact]
    public async Task FilterValueQuery_ReturnsDistinctPairs_KeepingRenamedSnapshotsAndMatchingTerm()
    {
        var (from, to, assignment) = await SeedAssignment();
        var package = await _db.Packages.AsNoTracking().OrderBy(p => p.Id).FirstAsync(TestContext.Current.CancellationToken);

        var renamed = await _db.Entities.FirstAsync(e => e.Id == to.Id, TestContext.Current.CancellationToken);
        renamed.Name = "Aktivitetslogg Omdøpt AS";
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        _db.AssignmentPackages.Add(new AssignmentPackage { Id = Guid.CreateVersion7(), AssignmentId = assignment.Id, PackageId = package.Id });
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var filter = new ActivityLogQueryFilter { InvolvedIds = [from.Id] };

        var pairs = await _query.GetFilterValuesAsync(ActivityLogFilterField.To, filter, term: null, ActivityLogFilterValueOrder.Name, 100, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, pairs.Items.Count);
        Assert.All(pairs.Items, p => Assert.Equal(to.Id, p.Id));
        Assert.Contains(pairs.Items, p => p.Name == "Aktivitetslogg Til AS");
        Assert.Contains(pairs.Items, p => p.Name == "Aktivitetslogg Omdøpt AS");

        var termMatch = await _query.GetFilterValuesAsync(ActivityLogFilterField.To, filter, term: "omdøpt", ActivityLogFilterValueOrder.Name, 100, cancellationToken: TestContext.Current.CancellationToken);
        var single = Assert.Single(termMatch.Items);
        Assert.Equal("Aktivitetslogg Omdøpt AS", single.Name);

        var newestFirst = await _query.GetFilterValuesAsync(ActivityLogFilterField.To, filter, term: null, ActivityLogFilterValueOrder.When, 100, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("Aktivitetslogg Omdøpt AS", newestFirst.Items[0].Name);
    }

    [Fact]
    public async Task FilterValueQuery_RoleAndPackage_UseCurrentNameAndMatchTermInAnyLanguage()
    {
        var (from, _, assignment) = await SeedAssignment();
        var package = PackageConstants.AllEntities().First(p => p.EN is not null && p.NN is not null);
        _db.AssignmentPackages.Add(new AssignmentPackage { Id = Guid.CreateVersion7(), AssignmentId = assignment.Id, PackageId = package.Id });
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var filter = new ActivityLogQueryFilter { InvolvedIds = [from.Id] };
        var ct = TestContext.Current.CancellationToken;

        // The assignment and its package event both carry the role, but the role is listed once.
        var roles = await _query.GetFilterValuesAsync(ActivityLogFilterField.Role, filter, term: null, ActivityLogFilterValueOrder.Name, 100, cancellationToken: ct);
        var role = Assert.Single(roles.Items);
        Assert.Equal(RoleConstants.Rightholder.Id, role.Id);
        Assert.Equal("Rettighetshaver", role.Name);

        // An English term finds the role for a bokmål reader, and an English reader sees English.
        var englishTerm = await _query.GetFilterValuesAsync(ActivityLogFilterField.Role, filter, term: "rightholder", ActivityLogFilterValueOrder.Name, 100, cancellationToken: ct);
        Assert.Equal("Rettighetshaver", Assert.Single(englishTerm.Items).Name);

        var bokmalTermInEnglish = await _query.GetFilterValuesAsync(ActivityLogFilterField.Role, filter, term: "rettighets", ActivityLogFilterValueOrder.Name, 100, languageCode: "eng", cancellationToken: ct);
        Assert.Equal("Rightholder", Assert.Single(bokmalTermInEnglish.Items).Name);

        var nynorskTerm = await _query.GetFilterValuesAsync(ActivityLogFilterField.Role, filter, term: "rettshavar", ActivityLogFilterValueOrder.Name, 100, languageCode: "nno", cancellationToken: ct);
        Assert.Equal("Rettshavar", Assert.Single(nynorskTerm.Items).Name);

        var packageEnglishName = package.TranslateField("eng", "Name", null);
        var packages = await _query.GetFilterValuesAsync(ActivityLogFilterField.Package, filter, term: packageEnglishName, ActivityLogFilterValueOrder.Name, 100, cancellationToken: ct);
        var packageValue = Assert.Single(packages.Items);
        Assert.Equal(package.Id, packageValue.Id);
        Assert.Equal(package.Entity.Name, packageValue.Name);

        var noMatch = await _query.GetFilterValuesAsync(ActivityLogFilterField.Role, filter, term: "finnes-ikke-i-noe-sprak", ActivityLogFilterValueOrder.Name, 100, cancellationToken: ct);
        Assert.Empty(noMatch.Items);
    }

    [Fact]
    public async Task FilterValueQuery_Resource_FollowsRenameAndMatchesTranslatedName()
    {
        var (from, _, assignment) = await SeedAssignment();
        var ct = TestContext.Current.CancellationToken;

        var resourceType = new ResourceType { Id = Guid.CreateVersion7(), Name = $"activitylog-rt-{Guid.NewGuid():N}" };
        var resource = new Resource
        {
            Id = Guid.CreateVersion7(),
            Name = "Aktivitetslogg Ressurs Gammel",
            RefId = $"activitylog-resource-{Guid.NewGuid():N}",
            Description = "Test resource for activity log",
            TypeId = resourceType.Id,
            ProviderId = ProviderConstants.Altinn3,
        };

        _db.Set<ResourceType>().Add(resourceType);
        _db.Set<Resource>().Add(resource);
        await _db.SaveChangesAsync(Seeder, ct);
        _db.AssignmentResources.Add(new AssignmentResource { Id = Guid.CreateVersion7(), AssignmentId = assignment.Id, ResourceId = resource.Id });
        await _db.SaveChangesAsync(Seeder, ct);

        // Rename after the event and add an English translation: the value follows the current name.
        var tracked = await _db.Set<Resource>().AsTracking().FirstAsync(r => r.Id == resource.Id, ct);
        tracked.Name = "Aktivitetslogg Ressurs Ny";
        _db.TranslationEntries.Add(new TranslationEntry { Id = resource.Id, Type = nameof(Resource), LanguageCode = "eng", FieldName = "Name", Value = "Activity log resource" });
        await _db.SaveChangesAsync(Seeder, ct);

        var filter = new ActivityLogQueryFilter { InvolvedIds = [from.Id] };

        var resources = await _query.GetFilterValuesAsync(ActivityLogFilterField.Resource, filter, term: null, ActivityLogFilterValueOrder.Name, 100, cancellationToken: ct);
        var value = Assert.Single(resources.Items);
        Assert.Equal(resource.Id, value.Id);
        Assert.Equal("Aktivitetslogg Ressurs Ny", value.Name);

        var oldName = await _query.GetFilterValuesAsync(ActivityLogFilterField.Resource, filter, term: "gammel", ActivityLogFilterValueOrder.Name, 100, cancellationToken: ct);
        Assert.Empty(oldName.Items);

        var englishTerm = await _query.GetFilterValuesAsync(ActivityLogFilterField.Resource, filter, term: "activity log resource", ActivityLogFilterValueOrder.Name, 100, languageCode: "eng", cancellationToken: ct);
        Assert.Equal("Activity log resource", Assert.Single(englishTerm.Items).Name);
    }

    [Fact]
    public async Task Service_Enrich_FillsCurrentNamesAndTextInLanguage()
    {
        var (from, _, assignment) = await SeedAssignment();
        var package = PackageConstants.AllEntities().First(p => p.EN is not null);
        var assignmentPackage = new AssignmentPackage { Id = Guid.CreateVersion7(), AssignmentId = assignment.Id, PackageId = package.Id };
        _db.AssignmentPackages.Add(assignmentPackage);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var service = new Altinn.AccessMgmt.Core.Services.ActivityLogService(_query, _names);
        var filter = new ActivityLogQueryFilter { ItemIds = [assignment.Id, assignmentPackage.Id] };

        // Without enrich only the ids are served, and no text.
        var plain = await service.GetConnectionsActivityLog(from.Id, direction: null, filter, 100, 0, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, plain.Items.Count);
        Assert.All(plain.Items, e =>
        {
            Assert.Equal(RoleConstants.Rightholder.Id, e.RoleId);
            Assert.Null(e.RoleName);
            Assert.Null(e.PackageName);
            Assert.Null(e.ResourceName);
            Assert.Null(e.Text);
        });

        var bokmal = await service.GetConnectionsActivityLog(from.Id, direction: null, filter, 100, 0, enrich: true, cancellationToken: TestContext.Current.CancellationToken);
        Assert.All(bokmal.Items, e => Assert.Equal("Rettighetshaver", e.RoleName));

        var english = await service.GetConnectionsActivityLog(from.Id, direction: null, filter, 100, 0, enrich: true, languageCode: "eng", cancellationToken: TestContext.Current.CancellationToken);
        Assert.All(english.Items, e => Assert.Equal("Rightholder", e.RoleName));
        Assert.All(english.Items, e => Assert.Null(e.ViaRoleName));

        var packageEntry = Assert.Single(english.Items, e => e.ItemId == assignmentPackage.Id);
        Assert.Equal(package.TranslateField("eng", "Name", null), packageEntry.PackageName);
        Assert.Null(Assert.Single(english.Items, e => e.ItemId == assignment.Id).PackageName);

        // The text is built from the same looked-up names, in the same language.
        Assert.Equal($"{packageEntry.ToName} was granted the access package “{packageEntry.PackageName}” at {packageEntry.FromName} by {packageEntry.ByName}", packageEntry.Text);
        var bokmalPackageEntry = Assert.Single(bokmal.Items, e => e.ItemId == assignmentPackage.Id);
        Assert.Equal($"{bokmalPackageEntry.ToName} fikk tilgangspakken «{package.Entity.Name}» hos {bokmalPackageEntry.FromName} tildelt av {bokmalPackageEntry.ByName}", bokmalPackageEntry.Text);
    }

    [Fact]
    public async Task FilterValueService_IgnoresOwnFieldFilterButAppliesOthers()
    {
        var (from, to, _) = await SeedAssignment();
        var service = new Altinn.AccessMgmt.Core.Services.ActivityLogService(_query, _names);

        var ownFieldIgnored = await service.GetConnectionsActivityLogFilterValues(
            from.Id, direction: null, ActivityLogFilterField.To,
            new ActivityLogQueryFilter { ToIds = [Guid.NewGuid()] },
            term: null, ActivityLogFilterValueOrder.Name, 100, 0, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(ownFieldIgnored.Items, p => p.Id == to.Id);

        var otherFieldApplies = await service.GetConnectionsActivityLogFilterValues(
            from.Id, direction: null, ActivityLogFilterField.Role,
            new ActivityLogQueryFilter { ToIds = [Guid.NewGuid()] },
            term: null, ActivityLogFilterValueOrder.Name, 100, 0, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(otherFieldApplies.Items);
    }

    [Fact]
    public async Task Service_NeverMixesMaskinportenSchemaEvents()
    {
        var (from, to, rightholderAssignment) = await SeedAssignment();
        var supplierAssignment = new Assignment { Id = Guid.CreateVersion7(), FromId = from.Id, ToId = to.Id, RoleId = RoleConstants.Supplier };
        _db.Assignments.Add(supplierAssignment);
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var service = new Altinn.AccessMgmt.Core.Services.ActivityLogService(_query, _names);

        // The regular surface always hides the Supplier-role (Maskinporten schema) events,
        // from entries and filter values alike.
        var entries = await service.GetConnectionsActivityLog(
            from.Id, direction: null, new ActivityLogQueryFilter(), 100, 0, cancellationToken: TestContext.Current.CancellationToken);
        Assert.DoesNotContain(entries.Items, e => e.ItemId == supplierAssignment.Id);
        Assert.Contains(entries.Items, e => e.ItemId == rightholderAssignment.Id);

        var roles = await service.GetConnectionsActivityLogFilterValues(
            from.Id, direction: null, ActivityLogFilterField.Role, new ActivityLogQueryFilter(),
            term: null, ActivityLogFilterValueOrder.Name, 100, 0, cancellationToken: TestContext.Current.CancellationToken);
        Assert.DoesNotContain(roles.Items, r => r.Id == RoleConstants.Supplier.Id);

        // The maskinporten surface serves only that slice — the two can never mix.
        var mps = await service.GetMaskinportenSchemaActivityLog(
            from.Id, direction: null, new ActivityLogQueryFilter(), 100, 0, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(mps.Items, e => e.ItemId == supplierAssignment.Id);
        Assert.DoesNotContain(mps.Items, e => e.ItemId == rightholderAssignment.Id);

        // Even a role-field lookup stays inside the slice.
        var mpsRoles = await service.GetMaskinportenSchemaActivityLogFilterValues(
            from.Id, direction: null, ActivityLogFilterField.Role, new ActivityLogQueryFilter(),
            term: null, ActivityLogFilterValueOrder.Name, 100, 0, cancellationToken: TestContext.Current.CancellationToken);
        Assert.All(mpsRoles.Items, r => Assert.Equal(RoleConstants.Supplier.Id, r.Id));

        // The raw query has no default exclusion, and the exclusion alone must not count as
        // a narrowing filter.
        var raw = await _query.GetAsync(new ActivityLogQueryFilter { InvolvedIds = [from.Id] }, 100, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(raw.Items, e => e.ItemId == supplierAssignment.Id);
        Assert.False(new ActivityLogQueryFilter { ExcludeRoleIds = [RoleConstants.Supplier.Id] }.HasAny);
    }

    [Fact]
    public async Task FilterValueQuery_ResolvesActivityTypeAndSourceValues()
    {
        var (from, _, assignment) = await SeedAssignment();
        var package = await _db.Packages.AsNoTracking().OrderBy(p => p.Id).FirstAsync(TestContext.Current.CancellationToken);

        _db.AssignmentPackages.Add(new AssignmentPackage { Id = Guid.CreateVersion7(), AssignmentId = assignment.Id, PackageId = package.Id });
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var filter = new ActivityLogQueryFilter { InvolvedIds = [from.Id] };

        var activityTypes = await _query.GetFilterValuesAsync(ActivityLogFilterField.ActivityType, filter, term: null, ActivityLogFilterValueOrder.Name, 100, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(activityTypes.Items, p => p.Id == ActivityTypeConstants.AssignmentCreated.Id && p.Name == ActivityTypeConstants.AssignmentCreated.Entity.Name);
        Assert.Contains(activityTypes.Items, p => p.Id == ActivityTypeConstants.AssignmentPackageCreated.Id);

        var sources = await _query.GetFilterValuesAsync(ActivityLogFilterField.Source, filter, term: null, ActivityLogFilterValueOrder.Name, 100, cancellationToken: TestContext.Current.CancellationToken);
        var sourcePair = Assert.Single(sources.Items);
        Assert.Equal(SystemEntityConstants.StaticDataIngest.Id, sourcePair.Id);
        Assert.Equal("StaticDataIngest", sourcePair.Name);
    }

    [Fact]
    public async Task FilterValueQuery_TranslatesActivityTypeNamesBeforeTermMatch()
    {
        var (from, _, _) = await SeedAssignment();
        var filter = new ActivityLogQueryFilter { InvolvedIds = [from.Id] };

        var english = await _query.GetFilterValuesAsync(ActivityLogFilterField.ActivityType, filter, term: null, ActivityLogFilterValueOrder.Name, 100, languageCode: "eng", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(english.Items, p => p.Id == ActivityTypeConstants.AssignmentCreated.Id && p.Name == "Role assignment created");

        // The term matches the translated name, not the bokmål one.
        var englishTerm = await _query.GetFilterValuesAsync(ActivityLogFilterField.ActivityType, filter, term: "role assignment", ActivityLogFilterValueOrder.Name, 100, languageCode: "eng", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(englishTerm.Items, p => p.Id == ActivityTypeConstants.AssignmentCreated.Id);

        var bokmalTermInEnglish = await _query.GetFilterValuesAsync(ActivityLogFilterField.ActivityType, filter, term: "rolletildeling", ActivityLogFilterValueOrder.Name, 100, languageCode: "eng", cancellationToken: TestContext.Current.CancellationToken);
        Assert.DoesNotContain(bokmalTermInEnglish.Items, p => p.Id == ActivityTypeConstants.AssignmentCreated.Id);

        var unknownCodeFallsBack = await _query.GetFilterValuesAsync(ActivityLogFilterField.ActivityType, filter, term: null, ActivityLogFilterValueOrder.Name, 100, languageCode: "xyz", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(unknownCodeFallsBack.Items, p => p.Id == ActivityTypeConstants.AssignmentCreated.Id && p.Name == ActivityTypeConstants.AssignmentCreated.Entity.Name);
    }

    [Fact]
    public async Task Service_AreaSurfacesClampTypesToTheirSlice()
    {
        var (from, _, assignment) = await SeedAssignment();
        var service = new Altinn.AccessMgmt.Core.Services.ActivityLogService(_query, _names);

        // A type filter outside the slice narrows to nothing — it never widens the surface.
        var requestsWithAssignmentType = await service.GetRequestActivityLog(
            from.Id, direction: null, new ActivityLogQueryFilter { Types = [ActivityLogType.Assignment] }, 100, 0, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(requestsWithAssignmentType.Items);

        var connectionsWithRequestType = await service.GetConnectionsActivityLog(
            from.Id, direction: null, new ActivityLogQueryFilter { Types = [ActivityLogType.Request] }, 100, 0, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(connectionsWithRequestType.Items);

        // Catalog combinations outside the slice clamp the same way instead of degrading to
        // no-filter.
        var requestsWithAssignmentKey = await service.GetRequestActivityLogFilterValues(
            from.Id, direction: null, ActivityLogFilterField.To,
            new ActivityLogQueryFilter { ActivityTypeKeys = [new(ActivityLogType.Assignment, null, ActivityLogTrigger.Created, null)] },
            term: null, ActivityLogFilterValueOrder.Name, 100, 0, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(requestsWithAssignmentKey.Items);

        // The slice's own surface still serves its events.
        var connections = await service.GetConnectionsActivityLog(
            from.Id, direction: null, new ActivityLogQueryFilter(), 100, 0, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(connections.Items, e => e.ItemId == assignment.Id);
    }

    [Fact]
    public async Task EnsureMonthPartitions_CreatesPartitionsAheadAndIsIdempotent()
    {
        // Further ahead than the migration's 24-month buffer, so the call has months to create.
        const int monthsAhead = ActivityLogPartitionMaintenance.DefaultMonthsAhead + 6;

        string partition;

        // One transaction, so now() — and with it the horizon — is the same for every statement
        // even if the test runs across a month boundary. Partition DDL is transactional, so the
        // rollback leaves the shared database as it was.
        await using (var transaction = await _db.Database.BeginTransactionAsync(TestContext.Current.CancellationToken))
        {
            partition = await PartitionName(monthsAhead);
            Assert.False(await PartitionExists(partition), $"{partition} should not exist before the call");
            var missing = await MissingMonthPartitions(monthsAhead);
            Assert.True(missing > 0);

            var first = await ActivityLogPartitionMaintenance.EnsureMonthPartitions(_db, monthsAhead, TestContext.Current.CancellationToken);
            Assert.Equal(new ActivityLogPartitionResult(missing, 0), first);
            Assert.True(await PartitionExists(partition), $"{partition} should exist after the call");

            var second = await ActivityLogPartitionMaintenance.EnsureMonthPartitions(_db, monthsAhead, TestContext.Current.CancellationToken);
            Assert.Equal(new ActivityLogPartitionResult(0, 0), second);

            await transaction.RollbackAsync(TestContext.Current.CancellationToken);
        }

        // The call ran in the caller's transaction, so nothing it created survives the rollback.
        Assert.False(await PartitionExists(partition), $"{partition} should be gone after the rollback");
    }

    [Fact]
    public async Task EnsureMonthPartitions_SkipsMonthWithRowsInDefaultPartition()
    {
        const int monthsAhead = ActivityLogPartitionMaintenance.DefaultMonthsAhead + 6;
        const int blockedMonth = ActivityLogPartitionMaintenance.DefaultMonthsAhead + 4;

        await using var transaction = await _db.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);

        var partition = await PartitionName(blockedMonth);
        Assert.False(await PartitionExists(partition), $"{partition} should not exist before the call");

        // With no partition for that month yet, the row is routed to the default partition.
        var when = await _db.Database
            .SqlQuery<DateTimeOffset>($"SELECT date_trunc('month', now() + make_interval(months => {blockedMonth})) + interval '1 day' AS \"Value\"")
            .SingleAsync(TestContext.Current.CancellationToken);
        _db.ActivityLogs.Add(new ActivityLog
        {
            Type = ActivityLogType.Assignment,
            Trigger = ActivityLogTrigger.Created,
            When = when,
            ItemId = Guid.CreateVersion7(),
        });
        await _db.SaveChangesAsync(Seeder, TestContext.Current.CancellationToken);

        var result = await ActivityLogPartitionMaintenance.EnsureMonthPartitions(_db, monthsAhead, TestContext.Current.CancellationToken);

        Assert.Equal(1, result.Skipped);
        Assert.False(await PartitionExists(partition), $"{partition} should still be missing");
    }

    [Fact]
    public async Task EnsureMonthPartitions_WithoutCallerTransaction_CommitsPartitions()
    {
        // Further ahead than the other partition tests, so their "missing before" checks are not
        // affected should cleanup ever fail.
        const int monthsAhead = ActivityLogPartitionMaintenance.DefaultMonthsAhead + 12;

        Assert.Null(_db.Database.CurrentTransaction);
        var before = await ChildPartitions(_db);

        try
        {
            // No caller transaction: the method opens and commits its own, as Init() relies on.
            var result = await ActivityLogPartitionMaintenance.EnsureMonthPartitions(_db, monthsAhead, TestContext.Current.CancellationToken);
            Assert.Equal(0, result.Skipped);
            Assert.True(result.Created > 0);

            // A fresh context on its own connection only sees committed partitions.
            await using var fresh = new AppDbContext(_options);
            var created = (await ChildPartitions(fresh)).Except(before).ToList();
            Assert.Equal(result.Created, created.Count);
        }
        finally
        {
            // Drop what the test committed, by comparing against the partitions that existed
            // before, so the cleanup holds even if the call ran across a month boundary.
            foreach (var partition in (await ChildPartitions(_db)).Except(before))
            {
                var sql = "DROP TABLE IF EXISTS dbo." + partition;
                await _db.Database.ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken);
            }
        }
    }

    [Fact]
    public async Task EnsureMonthPartitions_GivesUpOnLockContention_AndRollsBack()
    {
        // Missing months in this horizon force an ATTACH, which needs ACCESS EXCLUSIVE on the
        // default partition. Further ahead than the other partition tests, so they are unaffected.
        const int monthsAhead = ActivityLogPartitionMaintenance.DefaultMonthsAhead + 18;

        var before = await ChildPartitions(_db);

        // A reader on another connection holds ACCESS SHARE on the default partition.
        await using var blocker = new AppDbContext(_options);
        await using var blockerTransaction = await blocker.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await blocker.Database.ExecuteSqlRawAsync("LOCK TABLE dbo.activitylog_default IN ACCESS SHARE MODE", TestContext.Current.CancellationToken);

        try
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var ex = await Assert.ThrowsAsync<Npgsql.PostgresException>(
                () => ActivityLogPartitionMaintenance.EnsureMonthPartitions(_db, monthsAhead, TestContext.Current.CancellationToken));
            stopwatch.Stop();

            Assert.Equal(Npgsql.PostgresErrorCodes.LockNotAvailable, ex.SqlState);

            // Bounded by lock_timeout, not by the statement or command timeout.
            var lockTimeout = TimeSpan.FromSeconds(ActivityLogPartitionMaintenance.LockTimeoutSeconds);
            Assert.InRange(stopwatch.Elapsed, lockTimeout - TimeSpan.FromSeconds(1), lockTimeout + TimeSpan.FromSeconds(10));
        }
        finally
        {
            await blockerTransaction.RollbackAsync(TestContext.Current.CancellationToken);
        }

        // The method's own transaction was rolled back, and the context is usable again.
        Assert.Null(_db.Database.CurrentTransaction);
        var after = await ChildPartitions(_db);
        var leaked = after.Except(before).ToList();
        foreach (var partition in leaked)
        {
            var sql = "DROP TABLE IF EXISTS dbo." + partition;
            await _db.Database.ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken);
        }

        Assert.Empty(leaked);
    }

    private static Task<List<string>> ChildPartitions(AppDbContext db) => db.Database
        .SqlQuery<string>($"""
            SELECT c.relname AS "Value"
            FROM pg_inherits i
            JOIN pg_class c ON c.oid = i.inhrelid
            WHERE i.inhparent = 'dbo.activitylog'::regclass
            """)
        .ToListAsync(TestContext.Current.CancellationToken);

    private Task<string> PartitionName(int monthsAhead) => _db.Database
        .SqlQuery<string>($"SELECT 'dbo.activitylog_p' || to_char(now() + make_interval(months => {monthsAhead}), 'YYYYMM') AS \"Value\"")
        .SingleAsync(TestContext.Current.CancellationToken);

    private Task<bool> PartitionExists(string partition) => _db.Database
        .SqlQuery<bool>($"SELECT to_regclass({partition}) IS NOT NULL AS \"Value\"")
        .SingleAsync(TestContext.Current.CancellationToken);

    /// <summary>Months from now up to the horizon that have no partition, as the function counts them.</summary>
    private Task<int> MissingMonthPartitions(int monthsAhead) => _db.Database
        .SqlQuery<int>($"""
            SELECT count(*)::int AS "Value"
            FROM generate_series(date_trunc('month', now()), now() + make_interval(months => {monthsAhead}), interval '1 month') AS month
            WHERE to_regclass('dbo.activitylog_p' || to_char(month, 'YYYYMM')) IS NULL
            """)
        .SingleAsync(TestContext.Current.CancellationToken);
}
