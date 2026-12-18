using System.Net;
using System.Runtime.CompilerServices;
using Altinn.AccessManagement.TestUtils.Fixtures;
using Altinn.AccessMgmt.Core.HostedServices.Contracts;
using Altinn.AccessMgmt.Core.HostedServices.Leases;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Extensions;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.Authorization.Api.Contracts.ResourceRegistry.Enums;
using Altinn.Authorization.Host.Lease;
using Altinn.Authorization.Integration.Platform;
using Altinn.Authorization.Integration.Platform.ResourceRegistry;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Altinn.AccessMgmt.Core.Tests.Integration.HostedServices.Services;

/// <summary>
/// <see cref="Altinn.AccessMgmt.Core.HostedServices.Services.ResourceSyncService"/>
/// </summary>
[IntegrationTest]
public class ResourceSyncServiceTest : IClassFixture<ApiFixture>
{
    private static readonly FakeResourceRegistry Registry = new();

    public ApiFixture Fixture { get; }

    public ResourceSyncServiceTest(ApiFixture fixture)
    {
        Fixture = fixture;

        // These tests cover the sync without the change feed. Set the flag explicitly, so local user secrets cannot turn it on.
        Fixture.WithDisabledFeatureFlag(AccessMgmtFeatureFlags.HostedServicesResourceRegistrySyncChangeFeed);
        Fixture.ConfigureServices(services =>
        {
            services.RemoveAll<IAltinnResourceRegistry>();
            services.AddSingleton<IAltinnResourceRegistry>(Registry);
        });
    }

    [Fact]
    public async Task SyncResourceOwners_WhenRegistryFails_ReturnsFalse()
    {
        Registry.ServiceOwnersResponse = Problem<ServiceOwners>();

        var svc = ResolveService();
        var result = await svc.SyncResourceOwners(TestContext.Current.CancellationToken);

        Assert.False(result);
    }

    [Fact]
    public async Task SyncResourceOwners_InsertsAndUpdatesProviders()
    {
        var newId = Guid.NewGuid();
        var existingId = Guid.NewGuid();

        await Fixture.QueryDb(async db =>
        {
            db.Providers.Add(new Provider
            {
                Id = existingId,
                Name = "Existing before",
                RefId = "100000001",
                Code = "rsst-existing",
                LogoUrl = "http://old-logo",
                TypeId = ProviderTypeConstants.ServiceOwner,
            });
            await db.SaveChangesAsync(new AuditValues(SystemEntityConstants.StaticDataIngest), TestContext.Current.CancellationToken);
        });

        Registry.ServiceOwnersResponse = Success(new ServiceOwners
        {
            Orgs = new Dictionary<string, ServiceOwner>
            {
                ["rsst-new"] = new()
                {
                    Id = newId,
                    Name = new ServiceOwnerName { Nb = "Brand new owner" },
                    Logo = "http://new-logo",
                    Orgnr = "100000002",
                },
                ["rsst-existing"] = new()
                {
                    Id = existingId,
                    Name = new ServiceOwnerName { Nb = "Existing renamed" },
                    Logo = "http://new-logo-2",
                    Orgnr = "100000003",
                },
            },
        });

        var svc = ResolveService();
        var result = await svc.SyncResourceOwners(TestContext.Current.CancellationToken);

        Assert.True(result);
        await Fixture.QueryDb(async db =>
        {
            var inserted = await db.Providers.AsNoTracking().FirstOrDefaultAsync(p => p.Id == newId, TestContext.Current.CancellationToken);
            Assert.NotNull(inserted);
            Assert.Equal("Brand new owner", inserted.Name);

            var updated = await db.Providers.AsNoTracking().FirstOrDefaultAsync(p => p.Id == existingId, TestContext.Current.CancellationToken);
            Assert.NotNull(updated);
            Assert.Equal("Existing renamed", updated.Name);
            Assert.Equal("http://new-logo-2", updated.LogoUrl);
        });
    }

    [Fact]
    public async Task SyncResourceOwners_LeavesProviderUntouched_WhenAllFieldsMatch()
    {
        var providerId = Guid.NewGuid();
        var name = "Stable provider";

        await Fixture.QueryDb(async db =>
        {
            db.Providers.Add(new Provider
            {
                Id = providerId,
                Name = name,
                RefId = "100000010",
                Code = "rsst-stable",
                LogoUrl = "http://stable-logo",
                TypeId = ProviderTypeConstants.ServiceOwner,
            });
            await db.SaveChangesAsync(new AuditValues(SystemEntityConstants.StaticDataIngest), TestContext.Current.CancellationToken);
        });

        Registry.ServiceOwnersResponse = Success(new ServiceOwners
        {
            Orgs = new Dictionary<string, ServiceOwner>
            {
                ["rsst-stable"] = new()
                {
                    Id = providerId,
                    Name = new ServiceOwnerName { Nb = name },
                    Logo = "http://stable-logo",
                    Orgnr = "100000010",
                },
            },
        });

        var svc = ResolveService();
        var result = await svc.SyncResourceOwners(TestContext.Current.CancellationToken);

        Assert.True(result);
    }

    [Fact]
    public async Task SyncResources_WhenStreamPageIsProblem_ReturnsEarly()
    {
        Registry.StreamPagesFactory = (_, _) => [Problem<PageStream<ResourceUpdatedModel>>()];

        var lease = new FakeLease();
        var svc = ResolveService();
        await svc.SyncResources(lease, TestContext.Current.CancellationToken);

        // A problem page stops the sync before any resource is processed, so the
        // lease watermark is never advanced (contrast the upsert test, which
        // asserts Since is set on success).
        Assert.Equal(default, lease.Data.Since);
    }

    [Fact]
    public async Task SyncResources_UpsertsRoleCodeAndAccessPackageSubjects()
    {
        var roleRefId = "rsst-resource-role-" + Guid.NewGuid().ToString("N");
        var packageRefId = "rsst-resource-pkg-" + Guid.NewGuid().ToString("N");

        Registry.ResourceFactory = identifier => identifier switch
        {
            string s when s == roleRefId => Success(NewResourceModel(roleRefId)),
            string s when s == packageRefId => Success(NewResourceModel(packageRefId)),
            _ => Problem<ResourceModel>(),
        };

        Registry.StreamPagesFactory = (_, _) => [Success(new PageStream<ResourceUpdatedModel>
        {
            Stats = new PageStream<ResourceUpdatedModel>.StatsStream(),
            Links = new PageStream<ResourceUpdatedModel>.LinksStream { Next = null },
            Data =
            [
                new ResourceUpdatedModel
                {
                    SubjectUrn = "urn:altinn:rolecode:priv",
                    ResourceUrn = "urn:altinn:resource:" + roleRefId,
                    UpdatedAt = DateTime.UtcNow,
                },
                new ResourceUpdatedModel
                {
                    SubjectUrn = "urn:altinn:accesspackage:jordbruk",
                    ResourceUrn = "urn:altinn:resource:" + packageRefId,
                    UpdatedAt = DateTime.UtcNow,
                },
                new ResourceUpdatedModel
                {
                    SubjectUrn = "urn:altinn:unknown:something",
                    ResourceUrn = "urn:altinn:resource:" + roleRefId,
                    UpdatedAt = DateTime.UtcNow,
                },
            ],
        })];

        var lease = new FakeLease();
        var svc = ResolveService();
        await svc.SyncResources(lease, TestContext.Current.CancellationToken);

        await Fixture.QueryDb(async db =>
        {
            var roleResource = await db.RoleResources
                .AsNoTracking()
                .Include(r => r.Resource)
                .Include(r => r.Role)
                .FirstOrDefaultAsync(r => r.Resource.RefId == roleRefId && r.Role.LegacyUrn == "urn:altinn:rolecode:priv", TestContext.Current.CancellationToken);
            Assert.NotNull(roleResource);

            var pkgResource = await db.PackageResources
                .AsNoTracking()
                .Include(r => r.Resource)
                .Include(r => r.Package)
                .FirstOrDefaultAsync(r => r.Resource.RefId == packageRefId && r.Package.Urn == "urn:altinn:accesspackage:jordbruk", TestContext.Current.CancellationToken);
            Assert.NotNull(pkgResource);
        });

        Assert.NotEqual(default, lease.Data.Since);
    }

    [Fact]
    public async Task SyncResources_DeletesRoleCodeAndAccessPackageLinks_WhenDeletedTrue()
    {
        var roleRefId = "rsst-del-role-" + Guid.NewGuid().ToString("N");
        var packageRefId = "rsst-del-pkg-" + Guid.NewGuid().ToString("N");

        // First create resources + links via a normal upsert pass.
        Registry.ResourceFactory = identifier => identifier == roleRefId
            ? Success(NewResourceModel(roleRefId))
            : identifier == packageRefId ? Success(NewResourceModel(packageRefId)) : Problem<ResourceModel>();

        Registry.StreamPagesFactory = (_, _) => [Success(new PageStream<ResourceUpdatedModel>
        {
            Stats = new PageStream<ResourceUpdatedModel>.StatsStream(),
            Links = new PageStream<ResourceUpdatedModel>.LinksStream { Next = null },
            Data =
            [
                new ResourceUpdatedModel
                {
                    SubjectUrn = "urn:altinn:rolecode:priv",
                    ResourceUrn = "urn:altinn:resource:" + roleRefId,
                    UpdatedAt = DateTime.UtcNow,
                },
                new ResourceUpdatedModel
                {
                    SubjectUrn = "urn:altinn:accesspackage:jordbruk",
                    ResourceUrn = "urn:altinn:resource:" + packageRefId,
                    UpdatedAt = DateTime.UtcNow,
                },
            ],
        })];

        await ResolveService().SyncResources(new FakeLease(), TestContext.Current.CancellationToken);

        // Then run a second pass with Deleted=true.
        Registry.StreamPagesFactory = (_, _) => [Success(new PageStream<ResourceUpdatedModel>
        {
            Stats = new PageStream<ResourceUpdatedModel>.StatsStream(),
            Links = new PageStream<ResourceUpdatedModel>.LinksStream { Next = null },
            Data =
            [
                new ResourceUpdatedModel
                {
                    SubjectUrn = "urn:altinn:rolecode:priv",
                    ResourceUrn = "urn:altinn:resource:" + roleRefId,
                    UpdatedAt = DateTime.UtcNow,
                    Deleted = true,
                },
                new ResourceUpdatedModel
                {
                    SubjectUrn = "urn:altinn:accesspackage:jordbruk",
                    ResourceUrn = "urn:altinn:resource:" + packageRefId,
                    UpdatedAt = DateTime.UtcNow,
                    Deleted = true,
                },
                new ResourceUpdatedModel
                {
                    SubjectUrn = "urn:altinn:unknown:x",
                    ResourceUrn = "urn:altinn:resource:" + roleRefId,
                    UpdatedAt = DateTime.UtcNow,
                    Deleted = true,
                },
            ],
        })];

        await ResolveService().SyncResources(new FakeLease(), TestContext.Current.CancellationToken);

        await Fixture.QueryDb(async db =>
        {
            var roleResource = await db.RoleResources
                .AsNoTracking()
                .Include(r => r.Resource)
                .FirstOrDefaultAsync(r => r.Resource.RefId == roleRefId, TestContext.Current.CancellationToken);
            Assert.Null(roleResource);

            var pkgResource = await db.PackageResources
                .AsNoTracking()
                .Include(r => r.Resource)
                .FirstOrDefaultAsync(r => r.Resource.RefId == packageRefId, TestContext.Current.CancellationToken);
            Assert.Null(pkgResource);
        });
    }

    [Fact]
    public async Task SyncResources_SkipsResource_WhenResourceUrnHasUnknownPrefix()
    {
        var refId = "rsst-noprefix-" + Guid.NewGuid().ToString("N");
        Registry.ResourceFactory = _ => Problem<ResourceModel>();
        Registry.StreamPagesFactory = (_, _) => [Success(new PageStream<ResourceUpdatedModel>
        {
            Stats = new PageStream<ResourceUpdatedModel>.StatsStream(),
            Links = new PageStream<ResourceUpdatedModel>.LinksStream { Next = null },
            Data =
            [
                new ResourceUpdatedModel
                {
                    SubjectUrn = "urn:altinn:rolecode:priv",
                    ResourceUrn = "totally-not-a-urn:" + refId,
                    UpdatedAt = DateTime.UtcNow,
                },
            ],
        })];

        var lease = new FakeLease();
        await ResolveService().SyncResources(lease, TestContext.Current.CancellationToken);

        // The unparseable resource URN is skipped, so the resource is never
        // processed and the lease watermark stays at its initial value.
        Assert.Equal(default, lease.Data.Since);
    }

    [Fact]
    public async Task SyncResources_ReturnsEarly_WhenResourceProcessingThrows()
    {
        var refId = "rsst-throw-" + Guid.NewGuid().ToString("N");

        // A resource with no competent authority makes ConvertToResource dereference
        // a null Orgcode and throw, which exercises the page-level catch that returns
        // early. (A non-existent role subject does not throw - UpsertRoleCodeResource
        // looks it up with FirstOrDefault and skips when absent - so it would not
        // reach this path.)
        Registry.ResourceFactory = _ => Success(new ResourceModel
        {
            Identifier = refId,
            Title = new ResourceTitle { Nb = "Resource " + refId },
            Description = new ResourceDescription { Nb = "Description for " + refId },
            HasCompetentAuthority = null,
            ResourceType = "GenericAccessResource",
        });
        Registry.StreamPagesFactory = (_, _) => [Success(new PageStream<ResourceUpdatedModel>
        {
            Stats = new PageStream<ResourceUpdatedModel>.StatsStream(),
            Links = new PageStream<ResourceUpdatedModel>.LinksStream { Next = null },
            Data =
            [
                new ResourceUpdatedModel
                {
                    SubjectUrn = "urn:altinn:rolecode:priv",
                    ResourceUrn = "urn:altinn:resource:" + refId,
                    UpdatedAt = DateTime.UtcNow,
                },
            ],
        })];

        var lease = new FakeLease();
        await ResolveService().SyncResources(lease, TestContext.Current.CancellationToken);

        // Processing the page throws, so the sync returns early and records no
        // progress: the lease watermark stays at its initial value, so the next run
        // retries from the same point instead of skipping the failed page.
        Assert.Equal(default, lease.Data.Since);
    }

    [Fact]
    public async Task SyncResources_DoesNotReadChangeFeed_WhenFeatureFlagIsOff()
    {
        Registry.StreamCalls.Clear();
        Registry.ChangePagesFactory = _ => [Problem<PageStream<ResourceChangeModel>>()];
        Registry.StreamPagesFactory = (_, _) => [];

        var lease = new FakeLease();
        await ResolveService().SyncResources(lease, TestContext.Current.CancellationToken);

        // With the change feed flag off, the sync reads only the updated feed, as before.
        Assert.Equal(["updated"], Registry.StreamCalls);
        Assert.Null(lease.Data.ResourceChangesNextPageLink);
    }

    [Fact]
    public async Task SyncResources_ImportsDelegableAccessListModeAndScopes_FromUpdatedFeed()
    {
        var refId = "rsst-updated-scopes-" + Guid.NewGuid().ToString("N");
        Registry.ResourceFactory = id => Success(MaskinportenResourceModel(id, delegable: false, "Enabled", "test:scope.a"));
        Registry.StreamPagesFactory = (_, _) => [Success(new PageStream<ResourceUpdatedModel>
        {
            Stats = new PageStream<ResourceUpdatedModel>.StatsStream(),
            Links = new PageStream<ResourceUpdatedModel>.LinksStream { Next = null },
            Data =
            [
                new ResourceUpdatedModel
                {
                    SubjectUrn = "urn:altinn:rolecode:priv",
                    ResourceUrn = "urn:altinn:resource:" + refId,
                    UpdatedAt = DateTime.UtcNow,
                },
            ],
        })];

        await ResolveService().SyncResources(new FakeLease(), TestContext.Current.CancellationToken);

        await Fixture.QueryDb(async db =>
        {
            var resource = await db.Resources
                .AsNoTracking()
                .Include(r => r.Scopes)
                .SingleOrDefaultAsync(r => r.RefId == refId, TestContext.Current.CancellationToken);
            Assert.NotNull(resource);
            Assert.False(resource.Delegable);
            Assert.Equal(ResourceAccessListMode.Enabled, resource.AccessListMode);
            Assert.Equal(["test:scope.a"], resource.Scopes.Select(s => s.Scope));
        });
    }

    [Fact]
    public async Task SyncResources_UpdatedFeedReturnsUnchangedRowAgain_KeepsTaggedEntries()
    {
        var refId = "rsst-updated-repeat-" + Guid.NewGuid().ToString("N");
        Registry.ResourceFactory = id => Success(MaskinportenResourceModel(id, delegable: true, "Enabled", "test:scope.a"));
        Registry.StreamPagesFactory = (_, _) => [Success(new PageStream<ResourceUpdatedModel>
        {
            Stats = new PageStream<ResourceUpdatedModel>.StatsStream(),
            Links = new PageStream<ResourceUpdatedModel>.LinksStream { Next = null },
            Data =
            [
                new ResourceUpdatedModel
                {
                    SubjectUrn = "urn:altinn:rolecode:priv",
                    ResourceUrn = "urn:altinn:resource:" + refId,
                    UpdatedAt = DateTime.UtcNow,
                },
            ],
        })];
        var cache = Fixture.Services.GetRequiredService<HybridCache>();
        var ct = TestContext.Current.CancellationToken;
        var lookupOnly = new HybridCacheEntryOptions { Flags = HybridCacheEntryFlags.DisableUnderlyingData };
        var lease = new FakeLease();

        // The first run imports the resource and its link, so the caches are invalidated.
        await cache.SetAsync("probe:resource:first", "stale", tags: ["resource"], cancellationToken: ct);
        await ResolveService().SyncResources(lease, ct);
        Assert.Null(await cache.GetOrCreateAsync<string>("probe:resource:first", _ => default, lookupOnly, cancellationToken: ct));

        // The updated feed is inclusive on since, so the next run upserts the same resource and link again and writes nothing.
        await cache.SetAsync("probe:resource:repeat", "kept", tags: ["resource"], cancellationToken: ct);
        await ResolveService().SyncResources(lease, ct);
        Assert.Equal("kept", await cache.GetOrCreateAsync<string>("probe:resource:repeat", _ => default, lookupOnly, cancellationToken: ct));
    }

    private IResourceSyncService ResolveService()
    {
        using var scope = Fixture.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IResourceSyncService>();
    }

    internal static ResourceModel NewResourceModel(string identifier) => new()
    {
        Identifier = identifier,
        Title = new ResourceTitle { Nb = "Resource " + identifier },
        Description = new ResourceDescription { Nb = "Description for " + identifier },
        HasCompetentAuthority = new ResourceHasCompetentAuthority
        {
            Orgcode = "sys-altinn3",
            Organization = "974760673",
        },
        ResourceType = "GenericAccessResource",
    };

    /// <summary>
    /// A Maskinporten schema with the given scopes, mixed with a reference of another type that is not a scope.
    /// </summary>
    internal static ResourceModel MaskinportenResourceModel(string identifier, bool delegable, string? accessListMode, params string[] scopes)
    {
        var model = NewResourceModel(identifier);
        model.ResourceType = "MaskinportenSchema";
        model.Delegable = delegable;
        model.AccessListMode = accessListMode;
        model.ResourceReferences =
        [
            .. scopes.Select(scope => new ResourceReference { ReferenceSource = "ExternalPlatform", ReferenceType = "MaskinportenScope", Reference = scope }),
            new ResourceReference { ReferenceSource = "Default", ReferenceType = "Uri", Reference = "https://example.test" },
        ];
        return model;
    }

    internal static PlatformResponse<T> Success<T>(T content) => new()
    {
        IsSuccessful = true,
        StatusCode = HttpStatusCode.OK,
        Content = content,
    };

    internal static PlatformResponse<T> Problem<T>() => new()
    {
        IsSuccessful = false,
        StatusCode = HttpStatusCode.InternalServerError,
    };

    internal sealed class FakeResourceRegistry : IAltinnResourceRegistry
    {
        public PlatformResponse<ServiceOwners> ServiceOwnersResponse { get; set; } = new() { IsSuccessful = true, Content = new ServiceOwners { Orgs = new Dictionary<string, ServiceOwner>() } };

        public Func<string, PlatformResponse<ResourceModel>> ResourceFactory { get; set; } = _ => new() { IsSuccessful = false };

        public Func<DateTime, string?, IEnumerable<PlatformResponse<PageStream<ResourceUpdatedModel>>>> StreamPagesFactory { get; set; } = (_, _) => [];

        public Func<string?, IEnumerable<PlatformResponse<PageStream<ResourceChangeModel>>>> ChangePagesFactory { get; set; } = _ => [];

        /// <summary>
        /// The feeds that were opened, in order: <c>changes</c> or <c>updated</c>.
        /// </summary>
        public List<string> StreamCalls { get; } = [];

        /// <summary>
        /// The resource identifiers fetched with <see cref="GetResource"/>, in order.
        /// </summary>
        public List<string> GetResourceCalls { get; } = [];

        public Task<PlatformResponse<ServiceOwners>> GetServiceOwners(CancellationToken cancellationToken = default) =>
            Task.FromResult(ServiceOwnersResponse);

        public Task<PlatformResponse<ResourceModel>> GetResource(string id, CancellationToken cancellationToken = default)
        {
            GetResourceCalls.Add(id);
            return Task.FromResult(ResourceFactory(id));
        }

        public Task<PlatformResponse<List<ResourceModel>>> GetResources(CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<IAsyncEnumerable<PlatformResponse<PageStream<ResourceUpdatedModel>>>> StreamResources(DateTime since = default, string nextPage = null, CancellationToken cancellationToken = default)
        {
            StreamCalls.Add("updated");
            var pages = StreamPagesFactory(since, nextPage);
            return Task.FromResult(ToAsync(pages, cancellationToken));
        }

        public Task<IAsyncEnumerable<PlatformResponse<PageStream<ResourceChangeModel>>>> StreamResourceChanges(string nextPage = null, CancellationToken cancellationToken = default)
        {
            StreamCalls.Add("changes");
            var pages = ChangePagesFactory(nextPage);
            return Task.FromResult(ToAsync(pages, cancellationToken));
        }

        private static async IAsyncEnumerable<PlatformResponse<PageStream<T>>> ToAsync<T>(
            IEnumerable<PlatformResponse<PageStream<T>>> pages,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var page in pages)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return page;
                await Task.Yield();
            }
        }
    }

    /// <summary>
    /// A lease that, like the real one, hands out a copy of its data, so <see cref="Data"/> is the persisted
    /// state and only changes when the service calls <c>Update</c>.
    /// </summary>
    internal sealed class FakeLease : ILease
    {
        public ResourceRegistryLease Data { get; set; } = new();

        public ValueTask DisposeAsync() => default;

        public Task<T> Get<T>(CancellationToken cancellationToken = default)
            where T : class, new()
        {
            if (Copy(Data) is T typed)
            {
                return Task.FromResult(typed);
            }

            return Task.FromResult(new T());
        }

        public Task Update<T>(T data, CancellationToken cancellationToken = default)
            where T : class, new()
        {
            if (data is ResourceRegistryLease lease)
            {
                Data = Copy(lease);
            }

            return Task.CompletedTask;
        }

        private static ResourceRegistryLease Copy(ResourceRegistryLease lease) => new()
        {
            Since = lease.Since,
            ResourceNextPageLink = lease.ResourceNextPageLink,
            ResourceChangesNextPageLink = lease.ResourceChangesNextPageLink,
        };

        public Task Update<T>(Action<T> configureData, CancellationToken cancellationToken = default)
            where T : class, new()
        {
            if (Data is T typed)
            {
                configureData(typed);
            }

            return Task.CompletedTask;
        }
    }
}
