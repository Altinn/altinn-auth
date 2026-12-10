
using Altinn.ResourceRegistry.Core.AccessLists;
using Altinn.ResourceRegistry.TestUtils;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using System.Collections.Immutable;

namespace Altinn.ResourceRegistry.Persistence.Tests;

public class AccessListsRepositoryTests : DbTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public AccessListsRepositoryTests(DbFixture dbFixture)
        : base(dbFixture)
    {
    }

    protected IAccessListsRepository Repository => Services.GetRequiredService<IAccessListsRepository>();

    protected NpgsqlDataSource DataSource => Services.GetRequiredService<NpgsqlDataSource>();

    protected override void ConfigureHost(IHostApplicationBuilder builder)
    {
        builder.AddPartyRegistryRepository();
        base.ConfigureHost(builder);
    }

    [Fact]
    public async Task CreatePartyRegistry()
    {
        var info1 = (await Repository.CreateAccessList("owner", "identifier", "name", "description", CancellationToken)).AsAccessListInfo();

        info1.ResourceOwner.Should().Be("owner");
        info1.Identifier.Should().Be("identifier");
        info1.Name.Should().Be("name");
        info1.Description.Should().Be("description");
        await CheckRegistryLookup(info1);

        // same owner, different identifier
        var info2 = (await Repository.CreateAccessList("owner", "identifier2", "name", "description", CancellationToken)).AsAccessListInfo();

        info2.ResourceOwner.Should().Be("owner");
        info2.Identifier.Should().Be("identifier2");
        info2.Name.Should().Be("name");
        info2.Description.Should().Be("description");
        await CheckRegistryLookup(info2);

        // different owner, same identifier
        var info3 = (await Repository.CreateAccessList("owner2", "identifier", "name", "description", CancellationToken)).AsAccessListInfo();

        info3.ResourceOwner.Should().Be("owner2");
        info3.Identifier.Should().Be("identifier");
        info3.Name.Should().Be("name");
        info3.Description.Should().Be("description");
        await CheckRegistryLookup(info3);

        // same owner, same identifier
        await Assert.ThrowsAsync<InvalidOperationException>(() => Repository.CreateAccessList("owner", "identifier", "name", "description", CancellationToken));

        // create or load existing
        var result = await Repository.LoadOrCreateAccessList("owner", "identifier", "wrong name", "wrong description", CancellationToken);
        var aggregate = result.Aggregate;
        result.IsNew.Should().BeFalse();
        aggregate.Name.Should().Be("name");
        aggregate.Description.Should().Be("description");

        // create or load new
        result = await Repository.LoadOrCreateAccessList("owner", "identifier3", "name3", "description3", CancellationToken);
        aggregate = result.Aggregate;
        result.IsNew.Should().BeTrue();
        Assert.NotNull(aggregate);

        var info4 = aggregate.AsAccessListInfo();
        info4.ResourceOwner.Should().Be("owner");
        info4.Identifier.Should().Be("identifier3");
        info4.Name.Should().Be("name3");
        info4.Description.Should().Be("description3");
        await CheckRegistryLookup(info4);
    }

    [Fact]
    public async Task LookupNonExisting()
    {
        var info = await Repository.LookupInfo("owner", "identifier", cancellationToken: CancellationToken);
        Assert.Null(info);

        info = await Repository.LookupInfo(Guid.NewGuid(), cancellationToken: CancellationToken);
        Assert.Null(info);
    }

    [Fact]
    public async Task UpdateRegistry()
    {
        var original = await Repository.CreateAccessList("owner", "identifier", "name", "description", CancellationToken);

        // update identifier
        {
            var aggregate = await Repository.LoadAccessList(original.Id, CancellationToken);
            Assert.NotNull(aggregate);
            aggregate.Update(identifier: "identifier2");
            await aggregate.SaveChanges(CancellationToken);

            var info = await Repository.LookupInfo(original.Id, cancellationToken: CancellationToken);
            Assert.NotNull(info);
            info.Identifier.Should().Be("identifier2");
            info.Name.Should().Be("name");
            info.Description.Should().Be("description");
            await CheckRegistryLookup(info);
            (await Repository.LookupInfo("owner", "identifier", cancellationToken: CancellationToken)).Should().BeNull();
        }


        // update identifier back
        {
            var aggregate = await Repository.LoadAccessList(original.Id, CancellationToken);
            Assert.NotNull(aggregate);
            aggregate.Update(identifier: "identifier");
            await aggregate.SaveChanges(CancellationToken);

            var info = await Repository.LookupInfo(original.Id, cancellationToken: CancellationToken);
            Assert.NotNull(info);
            info.Identifier.Should().Be("identifier");
            info.Name.Should().Be("name");
            info.Description.Should().Be("description");
            await CheckRegistryLookup(info);
            (await Repository.LookupInfo("owner", "identifier2", cancellationToken: CancellationToken)).Should().BeNull();
        }

        // update name and description
        {
            var aggregate = await Repository.LoadAccessList(original.Id, CancellationToken);
            Assert.NotNull(aggregate);
            aggregate.Update(name: "name2", description: "description2");
            await aggregate.SaveChanges(CancellationToken);

            var info = await Repository.LookupInfo(original.Id, cancellationToken: CancellationToken);
            Assert.NotNull(info);
            info.Identifier.Should().Be("identifier");
            info.Name.Should().Be("name2");
            info.Description.Should().Be("description2");
            await CheckRegistryLookup(info);
        }
    }

    [Fact]
    public async Task DeleteRegistry()
    {
        var original = await Repository.CreateAccessList("owner", "identifier", "name", "description", CancellationToken);

        // delete registry
        {
            var aggregate = await Repository.LoadAccessList(original.Id, CancellationToken);
            Assert.NotNull(aggregate);
            aggregate.Delete();
            await aggregate.SaveChanges(CancellationToken);

            (await Repository.LookupInfo("owner", "identifier", cancellationToken: CancellationToken)).Should().BeNull();
        }

        // check that the aggregate is still loadable
        {
            var aggregate = await Repository.LoadAccessList(original.Id, CancellationToken);
            Assert.NotNull(aggregate);
            aggregate.IsDeleted.Should().BeTrue();
        }
    }

    [Fact]
    public async Task AddAndRemoveResourceConnections()
    {
        const string ACTION_READ = "read";
        const string ACTION_WRITE = "write";

        const string RESOURCE1_NAME = "test1";
        const string RESOURCE2_NAME = "test2";

        // Insert a fake resource (we have a foreign constraint on the party registry table)
        await using var resourcemainCmd = DataSource.CreateCommand(/*strpsql*/"INSERT INTO resourceregistry.resource_identifier (identifier, created) VALUES (@name, NOW());");
        var namemainParam = resourcemainCmd.Parameters.Add("name", NpgsqlTypes.NpgsqlDbType.Text);
        namemainParam.Value = RESOURCE1_NAME;
        await resourcemainCmd.ExecuteNonQueryAsync(CancellationToken);
        namemainParam.Value = RESOURCE2_NAME;
        await resourcemainCmd.ExecuteNonQueryAsync(CancellationToken);

        await using var resourceCmd = DataSource.CreateCommand(/*strpsql*/"INSERT INTO resourceregistry.resources (identifier, created, serviceresourcejson) VALUES (@name, NOW(), @json);");
        var nameParam = resourceCmd.Parameters.Add("name", NpgsqlTypes.NpgsqlDbType.Text);
        var jsonParam = resourceCmd.Parameters.Add("json", NpgsqlTypes.NpgsqlDbType.Jsonb);
        jsonParam.Value = "{}";

        nameParam.Value = RESOURCE1_NAME;
        await resourceCmd.ExecuteNonQueryAsync(CancellationToken);
        nameParam.Value = RESOURCE2_NAME;
        await resourceCmd.ExecuteNonQueryAsync(CancellationToken);

        // Create a couple registries
        var original1 = await Repository.CreateAccessList("owner", "identifier1", "name", "description", CancellationToken);
        var original2 = await Repository.CreateAccessList("owner", "identifier2", "name", "description", CancellationToken);

        // Check that we have no connections
        (await Repository.GetAccessListResourceConnections(original1.Id, continueFrom: null, count: 20, includeActions: true, cancellationToken: CancellationToken))!.Value.Should().BeEmpty();
        (await Repository.GetAccessListResourceConnections(original2.Id, continueFrom: null, count: 20, includeActions: true, cancellationToken: CancellationToken))!.Value.Should().BeEmpty();

        // Check that we can add a connection with empty actions list
        {
            var aggregate = await Repository.LoadAccessList(original1.Id, CancellationToken);
            Assert.NotNull(aggregate);
            var connection = aggregate.AddResourceConnection(RESOURCE1_NAME, ImmutableArray<string>.Empty);
            await aggregate.SaveChanges(CancellationToken);

            connection.ResourceIdentifier.Should().Be(RESOURCE1_NAME);
            connection.Actions.Should().BeEmpty();

            var connections = await Repository.GetAccessListResourceConnections(original1.Id, continueFrom: null, count: 20, includeActions: true, cancellationToken: CancellationToken);
            Assert.NotNull(connections);
            connections.Value.Should().ContainSingle();
            connections.Value[0].ResourceIdentifier.Should().Be(RESOURCE1_NAME);
            connections.Value[0].Actions.Should().BeEmpty();

            var info = await Repository.LookupInfo(original1.Id, AccessListIncludes.ResourceConnectionsActions, CancellationToken);
            Assert.NotNull(info);
            Assert.NotNull(info.ResourceConnections);
            info.ResourceConnections.Should().ContainSingle();
            info.ResourceConnections[0].ResourceIdentifier.Should().Be(RESOURCE1_NAME);
            info.ResourceConnections[0].Actions.Should().BeEmpty();
        }

        // check that we can add actions to the resource connection
        {
            var aggregate = await Repository.LoadAccessList(original1.ResourceOwner, original1.Identifier, CancellationToken);
            Assert.NotNull(aggregate);
            var connection = aggregate.AddResourceConnectionActions(RESOURCE1_NAME, ImmutableArray.Create(ACTION_READ, ACTION_WRITE));
            await aggregate.SaveChanges(CancellationToken);

            connection.ResourceIdentifier.Should().Be(RESOURCE1_NAME);
            connection.Actions.Should().HaveCount(2)
                .And.Contain(ACTION_READ)
                .And.Contain(ACTION_WRITE);

            var connections = await Repository.GetAccessListResourceConnections(original1.ResourceOwner, original1.Identifier, continueFrom: null, count: 20, includeActions: true, cancellationToken: CancellationToken);
            Assert.NotNull(connections);
            connections.Value.Should().ContainSingle();
            connections.Value[0].ResourceIdentifier.Should().Be(RESOURCE1_NAME);
            connections.Value[0].Actions.Should().HaveCount(2)
                .And.Contain(ACTION_READ)
                .And.Contain(ACTION_WRITE);
        }

        // check that we can add another connection
        {
            var aggregate = await Repository.LoadAccessList(original1.ResourceOwner, original1.Identifier, CancellationToken);
            Assert.NotNull(aggregate);
            var connection = aggregate.AddResourceConnection(RESOURCE2_NAME, ImmutableArray.Create(ACTION_READ));
            await aggregate.SaveChanges(CancellationToken);

            connection.ResourceIdentifier.Should().Be(RESOURCE2_NAME);
            connection.Actions.Should().HaveCount(1)
                .And.Contain(ACTION_READ);

            var connections = await Repository.GetAccessListResourceConnections(original1.ResourceOwner, original1.Identifier, continueFrom: null, count: 20, includeActions: true, cancellationToken: CancellationToken);
            Assert.NotNull(connections);
            connections.Value.Should().HaveCount(2);
            connections.Value.Should().ContainSingle(c => c.ResourceIdentifier == RESOURCE1_NAME)
                .Which.Actions.Should().HaveCount(2)
                .And.Contain(ACTION_READ)
                .And.Contain(ACTION_WRITE);
            connections.Value.Should().ContainSingle(c => c.ResourceIdentifier == RESOURCE2_NAME)
                .Which.Actions.Should().HaveCount(1)
                .And.Contain(ACTION_READ);
        }

        // check that we can remove an action from one of the connections
        {
            var aggregate = await Repository.LoadAccessList(original1.ResourceOwner, original1.Identifier, CancellationToken);
            Assert.NotNull(aggregate);
            var connection = aggregate.RemoveResourceConnectionActions(RESOURCE1_NAME, ImmutableArray.Create(ACTION_READ));
            await aggregate.SaveChanges(CancellationToken);

            connection.ResourceIdentifier.Should().Be(RESOURCE1_NAME);
            connection.Actions.Should().HaveCount(1)
                .And.Contain(ACTION_WRITE);

            var connections = await Repository.GetAccessListResourceConnections(original1.ResourceOwner, original1.Identifier, continueFrom: null, count: 20, includeActions: true, cancellationToken: CancellationToken);
            Assert.NotNull(connections);
            connections.Value.Should().HaveCount(2);
            connections.Value.Should().ContainSingle(c => c.ResourceIdentifier == RESOURCE1_NAME)
                .Which.Actions.Should().HaveCount(1)
                .And.Contain(ACTION_WRITE);
            connections.Value.Should().ContainSingle(c => c.ResourceIdentifier == RESOURCE2_NAME)
                .Which.Actions.Should().HaveCount(1)
                .And.Contain(ACTION_READ);
        }

        // check that we can remote a connection
        {
            var aggregate = await Repository.LoadAccessList(original1.ResourceOwner, original1.Identifier, CancellationToken);
            Assert.NotNull(aggregate);
            var connection = aggregate.RemoveResourceConnection(RESOURCE1_NAME);
            await aggregate.SaveChanges(CancellationToken);

            connection.ResourceIdentifier.Should().Be(RESOURCE1_NAME);
            connection.Actions.Should().HaveCount(1)
                .And.Contain(ACTION_WRITE);

            var connections = await Repository.GetAccessListResourceConnections(original1.ResourceOwner, original1.Identifier, continueFrom: null, count: 20, includeActions: true, cancellationToken: CancellationToken);
            Assert.NotNull(connections);
            connections.Value.Should().HaveCount(1);
            connections.Value.Should().ContainSingle(c => c.ResourceIdentifier == RESOURCE2_NAME)
                .Which.Actions.Should().HaveCount(1)
                .And.Contain(ACTION_READ);
        }

        // check that we can get a list of all lists with all connections
        {
            var aggregate2 = await Repository.LoadAccessList(original2.ResourceOwner, original2.Identifier, CancellationToken);
            Assert.NotNull(aggregate2);
            aggregate2.AddResourceConnection(RESOURCE1_NAME, ImmutableArray.Create(ACTION_READ));
            aggregate2.AddResourceConnection(RESOURCE2_NAME, ImmutableArray.Create(ACTION_WRITE));
            await aggregate2.SaveChanges(CancellationToken);

            var infos = await Repository.GetAccessListsByOwner(original1.ResourceOwner, continueFrom: null, 10, AccessListIncludes.ResourceConnections, cancellationToken: CancellationToken);
            Assert.NotNull(infos);
            infos.Should().HaveCount(2);

            var info1 = infos.Should().ContainSingle(i => i.Identifier == original1.Identifier).Which;
            var info2 = infos.Should().ContainSingle(i => i.Identifier == original2.Identifier).Which;

            info1.ResourceConnections.Should().HaveCount(1);
            info2.ResourceConnections.Should().HaveCount(2);
        }
    }

    [Fact]
    public async Task AddRemoveMembers()
    {
        var member1 = Guid.NewGuid();
        var member2 = Guid.NewGuid();
        var member3 = Guid.NewGuid();
        var member4 = Guid.NewGuid();

        var info = await Repository.CreateAccessList("owner", "identifier", "name", "description", CancellationToken);

        // Check that we have no members
        {
            var memberships = await Repository.GetAccessListMemberships(info.Id, null, 100, CancellationToken);
            Assert.NotNull(memberships);
            memberships.Value.Should().BeEmpty();
        }

        // Add members
        {
            var aggregate = await Repository.LoadAccessList(info.Id, CancellationToken);
            Assert.NotNull(aggregate);
            aggregate.AddMembers([member1, member2]);
            await aggregate.SaveChanges(CancellationToken);

            var memberships = await Repository.GetAccessListMemberships(info.Id, null, 100, CancellationToken);
            Assert.NotNull(memberships);
            memberships.Value.Should().HaveCount(2)
                .And.Contain(m => m.PartyUuid == member1)
                .And.Contain(m => m.PartyUuid == member2);
        }

        // Add more members
        {
            var aggregate = await Repository.LoadAccessList(info.Id, CancellationToken);
            Assert.NotNull(aggregate);
            aggregate.AddMembers([member3, member4]);
            await aggregate.SaveChanges(CancellationToken);

            var memberships = await Repository.GetAccessListMemberships(info.Id, null, 100, CancellationToken);
            Assert.NotNull(memberships);
            memberships.Value.Should().HaveCount(4)
                .And.Contain(m => m.PartyUuid == member1)
                .And.Contain(m => m.PartyUuid == member2)
                .And.Contain(m => m.PartyUuid == member3)
                .And.Contain(m => m.PartyUuid == member4);
        }

        // Remove members
        {
            var aggregate = await Repository.LoadAccessList(info.Id, CancellationToken);
            Assert.NotNull(aggregate);
            aggregate.RemoveMembers([member2, member3]);
            await aggregate.SaveChanges(CancellationToken);

            var memberships = await Repository.GetAccessListMemberships(info.Id, null, 100, CancellationToken);
            Assert.NotNull(memberships);
            memberships.Value.Should().HaveCount(2)
                .And.Contain(m => m.PartyUuid == member1)
                .And.Contain(m => m.PartyUuid == member4);
        }

        // Remove remaining members
        {
            var aggregate = await Repository.LoadAccessList(info.Id, CancellationToken);
            Assert.NotNull(aggregate);
            aggregate.RemoveMembers([member1, member4]);
            await aggregate.SaveChanges(CancellationToken);

            var memberships = await Repository.GetAccessListMemberships(info.Id, null, 100, CancellationToken);
            Assert.NotNull(memberships);
            memberships.Value.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task CheckOptimisticConcurrency()
    {
        var original = await Repository.CreateAccessList("owner", "identifier", "name", "description", CancellationToken);

        var aggregate1 = await Repository.LoadAccessList(original.Id, CancellationToken);
        var aggregate2 = await Repository.LoadAccessList(original.Id, CancellationToken);

        Assert.NotNull(aggregate1);
        Assert.NotNull(aggregate2);
        aggregate1.Should().NotBeSameAs(aggregate2, "we should have to separate aggregate instances pointing to the same aggregate");

        // update something in aggregate 1
        aggregate1.Update(name: "name2");

        // update something else in aggregate 2
        aggregate2.AddMembers(ImmutableArray.Create(Guid.NewGuid()));

        // save aggregate 1
        await aggregate1.SaveChanges(CancellationToken);

        // try to save aggregate 2
        var exn = await aggregate2.Awaiting(x => x.SaveChanges()).Should().ThrowAsync<OptimisticConcurrencyException>();
        exn.Which.AggregateId.Should().Be(original.Id);
    }

    [Fact]
    public async Task SaveMultipleTimes()
    {
        var aggregate = await Repository.CreateAccessList("owner", "identifier", "name", "description", CancellationToken);

        aggregate.Update(name: "name2");
        await aggregate.SaveChanges(CancellationToken);

        await CheckRegistryLookup(aggregate.AsAccessListInfo());

        aggregate.Update(name: "name3");
        await aggregate.SaveChanges(CancellationToken);

        await CheckRegistryLookup(aggregate.AsAccessListInfo());
    }

    [Fact]
    public async Task SaveMultipleChangesAtOnce()
    {
        var party1 = Guid.NewGuid();
        var party2 = Guid.NewGuid();
        var party3 = Guid.NewGuid();

        var original = await Repository.CreateAccessList("owner", "identifier", "name", "description", CancellationToken);
        var originalVersion = original.CommittedVersion;

        original.Update(name: "name2");
        original.Update(name: "name3");
        original.AddMembers([party1, party2, party3]);
        original.RemoveMembers([party2]);
        await original.SaveChanges(CancellationToken);

        var newVersion = original.CommittedVersion;
        newVersion.Value.Should().BeGreaterThan(originalVersion.Value!.Value);

        await CheckRegistryLookup(original.AsAccessListInfo());
        var memberships = await Repository.GetAccessListMemberships(original.Id, null, 100, CancellationToken);
        Assert.NotNull(memberships);
        memberships.Value.Should().HaveCount(2)
            .And.Contain(m => m.PartyUuid == party1)
            .And.Contain(m => m.PartyUuid == party3);
    }

    [Fact]
    public async Task RaceMultipleLoadOrCreate()
    {
        const int WorkerCount = 10;

        var cancellationToken = CancellationToken;
        using var barrier = new Barrier(WorkerCount);
        var resultTasks = new List<Task<ulong>>(WorkerCount);

        for (var idx = 0; idx < WorkerCount; idx++)
        {
            var resultTask = Task.Run(async () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var resultSource = new TaskCompletionSource<Task<AccessListLoadOrCreateResult>>();
                var thread = new Thread(() =>
                {
                    try
                    {
                        barrier.SignalAndWait(cancellationToken);
                        cancellationToken.ThrowIfCancellationRequested();
                        var result = Repository.LoadOrCreateAccessList("owner", "identifier", $"name {idx}", $"description {idx}", cancellationToken);
                        resultSource.SetResult(result);
                    }
                    catch (OperationCanceledException e)
                    {
                        resultSource.TrySetCanceled(e.CancellationToken);
                    }
                    catch (Exception e)
                    {
                        resultSource.TrySetException(e);
                    }
                });

                thread.Start();
                var result = await resultSource.Task.Unwrap();
                return result.Aggregate.CommittedVersion.UnsafeValue;
            });

            resultTasks.Add(resultTask);
        }

        var versions = await Task.WhenAll(resultTasks);
        var expectedVersion = versions[0];
        versions.Should().AllSatisfy(version => version.Should().Be(expectedVersion));
    }

    private async Task CheckRegistryLookup(AccessListInfo info)
    {
        var lookup = await Repository.LookupInfo(info.ResourceOwner, info.Identifier);
        Assert.NotNull(lookup);
        lookup.ResourceOwner.Should().Be(info.ResourceOwner);
        lookup.Identifier.Should().Be(info.Identifier);
        lookup.Name.Should().Be(info.Name);
        lookup.Description.Should().Be(info.Description);

        lookup = await Repository.LookupInfo(info.Id);
        Assert.NotNull(lookup);
        lookup.ResourceOwner.Should().Be(info.ResourceOwner);
        lookup.Identifier.Should().Be(info.Identifier);
        lookup.Name.Should().Be(info.Name);
        lookup.Description.Should().Be(info.Description);
    }
}

