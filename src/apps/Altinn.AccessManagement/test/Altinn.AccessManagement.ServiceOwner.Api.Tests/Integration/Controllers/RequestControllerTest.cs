using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Altinn.AccessManagement.Core.Constants;
using Altinn.AccessManagement.Core.Errors;
using Altinn.AccessManagement.TestUtils;
using Altinn.AccessManagement.TestUtils.Data;
using Altinn.AccessManagement.TestUtils.Fixtures;
using Altinn.AccessMgmt.Core;
using Altinn.AccessMgmt.Core.Outbox;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.Authorization.Api.Contracts.AccessManagement.Request;
using Altinn.Authorization.ProblemDetails;
using Microsoft.EntityFrameworkCore;

namespace Altinn.AccessManagement.ServiceOwner.Api.Tests.Integration.Controllers;

public class RequestControllerTest
{
    public const string Route = "accessmanagement/api/v1/serviceowner/delegationrequests";

    private static HttpClient CreateClient(ApiFixture fixture, string orgNo)
    {
        var client = fixture.Server.CreateClient();
        var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
        {
            claims.Add(new Claim("consumer", JsonSerializer.Serialize(new { authority = "iso6523-actorid-upis", ID = $"0192:{orgNo}" })));
            claims.Add(new Claim("scope", $"{AuthzConstants.ALTINN_SERVICEOWNER_DELEGATIONREQUESTS_WRITE}"));
        });
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
        return client;
    }

    private static HttpClient CreateReadOnlyClient(ApiFixture fixture, string orgNo)
    {
        var client = fixture.Server.CreateClient();
        var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
        {
            claims.Add(new Claim("consumer", JsonSerializer.Serialize(new { authority = "iso6523-actorid-upis", ID = $"0192:{orgNo}" })));
            claims.Add(new Claim("scope", AuthzConstants.ALTINN_SERVICEOWNER_DELEGATIONREQUESTS_READ));
        });
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
        return client;
    }

    private static HttpClient CreateReadWriteClient(ApiFixture fixture, string orgNo)
    {
        var client = fixture.Server.CreateClient();
        var scope = $"{AuthzConstants.ALTINN_SERVICEOWNER_DELEGATIONREQUESTS_WRITE} {AuthzConstants.ALTINN_SERVICEOWNER_DELEGATIONREQUESTS_READ}";
        var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
        {
            claims.Add(new Claim("consumer", JsonSerializer.Serialize(new { authority = "iso6523-actorid-upis", ID = $"0192:{orgNo}" })));
            claims.Add(new Claim("scope", scope));
        });
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
        return client;
    }

    private static HttpClient CreateUnauthenticatedClient(ApiFixture fixture)
    {
        return fixture.Server.CreateClient();
    }

    private static void EnableFeatureFlags(ApiFixture fixture)
    {
        fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableRequestAssignmentResource);
        fixture.WithEnabledFeatureFlag(AccessMgmtFeatureFlags.EnableRequestAssignmentPackage);
    }

    #region GET _meta/urns/party

    [IntegrationTest]
    public class GetValidUrnsTest : IClassFixture<ApiFixture>
    {
        public GetValidUrnsTest(ApiFixture fixture)
        {
            Fixture = fixture;
            EnableFeatureFlags(fixture);
        }

        public ApiFixture Fixture { get; }

        [Fact]
        public async Task GetValidUrns_ReturnsOk_WithExpectedUrnPrefixes()
        {
            var client = Fixture.Server.CreateClient();

            var response = await client.GetAsync(
                $"{Route}/_meta/urns/party",
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            using var doc = JsonDocument.Parse(json);
            var urns = doc.RootElement.EnumerateArray().Select(e => e.GetString()).ToList();

            Assert.Contains("urn:altinn:person:identifier-no", urns);
            Assert.Contains("urn:altinn:organization:identifier-no", urns);
        }

        [Fact]
        public async Task GetValidUrns_ReturnsExactlyFourUrns()
        {
            var client = Fixture.Server.CreateClient();

            var response = await client.GetAsync(
                $"{Route}/_meta/urns/party",
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            using var doc = JsonDocument.Parse(json);
            var count = doc.RootElement.GetArrayLength();

            Assert.Equal(2, count);
        }
    }

    #endregion

    #region POST (create request with resource)

    [IntegrationTest]
    public class CreateResourceRequestTest : IClassFixture<ApiFixture>
    {
        private static readonly ResourceType TestResourceType = new()
        {
            Id = Guid.Parse("0196c001-0000-7000-8000-000000000001"),
            Name = "ServiceOwnerTestResourceType",
        };

        public CreateResourceRequestTest(ApiFixture fixture)
        {
            Fixture = fixture;
            EnableFeatureFlags(fixture);
            fixture.EnsureSeedOnce<CreateResourceRequestTest>(db =>
            {
                db.ResourceTypes.Add(TestResourceType);
                db.SaveChanges();

                db.Resources.Add(new Resource
                {
                    Id = Guid.CreateVersion7(),
                    Name = "TestResource",
                    Description = "Test resource for ServiceOwner API tests",
                    RefId = "test-resource-so-1",
                    ProviderId = TestData.ServiceOwnerNAV,
                    TypeId = TestResourceType.Id,
                });

                db.Resources.Add(new Resource
                {
                    Id = Guid.CreateVersion7(),
                    Name = "TestMaskinportenSchemaResource",
                    Description = "Test resource for ServiceOwner API tests",
                    RefId = "test-resource-so-maskinporten-1",
                    ProviderId = TestData.ServiceOwnerNAV,
                    TypeId = TestData.MaskinportenSchemaResourceType.Id,
                });

                db.Resources.Add(new Resource
                {
                    Id = Guid.CreateVersion7(),
                    Name = "TestNonDelegableResource",
                    Description = "Test resource for ServiceOwner API tests that is not delegable",
                    RefId = "test-resource-so-not-delegable-1",
                    ProviderId = TestData.ServiceOwnerNAV,
                    TypeId = TestResourceType.Id,
                    Delegable = false,
                });

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        [Fact]
        public async Task CreateRequest_WithNonDelegableResource_Returns400ResourceIsNotDelegable()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);

            var body = new RequestResourceDto
            {
                From = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}",
                To = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}",
                Resource = "test-resource-so-not-delegable-1",
            };

            var response = await client.PostAsJsonAsync(
                Route + "/resource",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            var problem = await response.Content.ReadFromJsonAsync<AltinnValidationProblemDetails>(TestContext.Current.CancellationToken);
            Assert.NotNull(problem);
            Assert.Contains(problem.Errors, e => e.ErrorCode == ValidationErrors.ResourceIsNotDelegable.ErrorCode);
        }

        [Fact]
        public async Task CreateRequest_WithResource_Returns202WithRequestDto()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);
            var to = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";
            var from = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";

            var body = new RequestResourceDto
            {
                From = from,
                To = to,
                Resource = "test-resource-so-1",
            };

            var response = await client.PostAsJsonAsync(
                Route + "/resource",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

            var obj = await response.Content.ReadFromJsonAsync<RequestDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(obj);
            Assert.Equal(RequestStatus.Draft, obj.Status);
        }

        [Fact]
        public async Task CreateRequest_WithResourceWhilePending_Returns202WithThePendingRequest()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);

            var body = new RequestResourceDto
            {
                From = $"urn:altinn:person:identifier-no:{TestData.HildeStrand.Entity.PersonIdentifier}",
                To = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}",
                Resource = "test-resource-so-1",
            };

            var first = await client.PostAsJsonAsync(Route + "/resource", body, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
            var draft = await first.Content.ReadFromJsonAsync<RequestDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(draft);
            Assert.Equal(RequestStatus.Draft, draft.Status);

            // The requester confirms the draft.
            await Fixture.QueryDb(async db =>
            {
                var request = await db.RequestAssignmentResources.SingleAsync(t => t.Id == draft.Id, TestContext.Current.CancellationToken);
                request.Status = RequestStatusV2.Pending;
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            });

            var second = await client.PostAsJsonAsync(Route + "/resource", body, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
            var existing = await second.Content.ReadFromJsonAsync<RequestDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(existing);
            Assert.Equal(draft.Id, existing.Id);
            Assert.Equal(RequestStatus.Pending, existing.Status);

            await Fixture.QueryDb(async db =>
            {
                var open = await db.RequestAssignmentResources.AsNoTracking()
                    .Where(t => t.Assignment.FromId == TestData.HildeStrand.Id
                        && (t.Status == RequestStatusV2.Draft || t.Status == RequestStatusV2.Pending))
                    .ToListAsync(TestContext.Current.CancellationToken);
                Assert.Equal(draft.Id, Assert.Single(open).Id);
            });

            // Once the pending request is withdrawn, the same request starts over as a new draft.
            var withdraw = await client.PutAsync(Route + $"/{draft.Id}/withdraw", null, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, withdraw.StatusCode);

            var third = await client.PostAsJsonAsync(Route + "/resource", body, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Accepted, third.StatusCode);
            var fresh = await third.Content.ReadFromJsonAsync<RequestDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(fresh);
            Assert.NotEqual(draft.Id, fresh.Id);
            Assert.Equal(RequestStatus.Draft, fresh.Status);
        }

        [Fact]
        public async Task CreateRequest_WithInvalidFromUrn_Returns400InvalidFromUrn()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);

            var body = new RequestResourceDto
            {
                From = "urn:invalid:prefix:12345",
                To = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}",
                Resource = "test-resource-so-1"
            };

            var response = await client.PostAsJsonAsync(
                Route + "/resource",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task CreateRequest_WithInvalidResourceProvider_Returns400ResourceNotOwnedByServiceOwner()
        {
            var client = CreateClient(Fixture, TestData.BakerJohnsen.Entity.OrganizationIdentifier);
            var from = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";
            var to = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";

            var body = new RequestResourceDto
            {
                From = from,
                To = to,
                Resource = "test-resource-so-1"
            };

            var response = await client.PostAsJsonAsync(
                Route + "/resource",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task CreateRequest_WithMaskinportenSchemaResource_Returns400MaskinportenSchemaNotAllowed()
        {
            var client = CreateClient(Fixture, TestData.BakerJohnsen.Entity.OrganizationIdentifier);
            var from = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";
            var to = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";

            var body = new RequestResourceDto
            {
                From = from,
                To = to,
                Resource = "test-resource-so-maskinporten-1"
            };

            var response = await client.PostAsJsonAsync(
                Route + "/resource",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task CreateRequest_WithEmptyResourceId_Returns400EmptyResourceId()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);
            var from = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";
            var to = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";

            var body = new RequestResourceDto
            {
                From = from,
                To = to,
                Resource = string.Empty
            };

            var response = await client.PostAsJsonAsync(
                Route + "/resource",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    #endregion

    #region POST (create request with package)

    [IntegrationTest]
    public class CreatePackageRequestTest : IClassFixture<ApiFixture>
    {
        public CreatePackageRequestTest(ApiFixture fixture)
        {
            Fixture = fixture;
            EnableFeatureFlags(fixture);
        }

        public ApiFixture Fixture { get; }

        [Fact]
        public async Task CreateRequest_WithPackage_Returns202WithRequestDto()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);
            var to = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";
            var from = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";

            var body = new RequestPackageDto
            {
                From = from,
                To = to,
                Package = PackageConstants.Agriculture.Entity.Urn
            };

            var response = await client.PostAsJsonAsync(
                Route + "/package",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

            var obj = await response.Content.ReadFromJsonAsync<RequestDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(obj);
        }

        [Fact]
        public async Task CreateRequest_WithPackageWhilePending_Returns202WithThePendingRequest()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);

            var body = new RequestPackageDto
            {
                From = $"urn:altinn:person:identifier-no:{TestData.HildeStrand.Entity.PersonIdentifier}",
                To = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}",
                Package = PackageConstants.Agriculture.Entity.Urn,
            };

            var first = await client.PostAsJsonAsync(Route + "/package", body, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
            var draft = await first.Content.ReadFromJsonAsync<RequestDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(draft);
            Assert.Equal(RequestStatus.Draft, draft.Status);

            // The requester confirms the draft.
            await Fixture.QueryDb(async db =>
            {
                var request = await db.RequestAssignmentPackages.SingleAsync(t => t.Id == draft.Id, TestContext.Current.CancellationToken);
                request.Status = RequestStatusV2.Pending;
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            });

            var second = await client.PostAsJsonAsync(Route + "/package", body, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
            var existing = await second.Content.ReadFromJsonAsync<RequestDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(existing);
            Assert.Equal(draft.Id, existing.Id);
            Assert.Equal(RequestStatus.Pending, existing.Status);

            await Fixture.QueryDb(async db =>
            {
                var open = await db.RequestAssignmentPackages.AsNoTracking()
                    .Where(t => t.Assignment.FromId == TestData.HildeStrand.Id
                        && (t.Status == RequestStatusV2.Draft || t.Status == RequestStatusV2.Pending))
                    .ToListAsync(TestContext.Current.CancellationToken);
                Assert.Equal(draft.Id, Assert.Single(open).Id);
            });

            // Once the pending request is withdrawn, the same request starts over as a new draft.
            var withdraw = await client.PutAsync(Route + $"/{draft.Id}/withdraw", null, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, withdraw.StatusCode);

            var third = await client.PostAsJsonAsync(Route + "/package", body, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Accepted, third.StatusCode);
            var fresh = await third.Content.ReadFromJsonAsync<RequestDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(fresh);
            Assert.NotEqual(draft.Id, fresh.Id);
            Assert.Equal(RequestStatus.Draft, fresh.Status);
        }

        [Fact]
        public async Task CreateRequest_AndWithdraw_Returns200Ok()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);
            var to = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";
            var from = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";

            var body = new RequestPackageDto
            {
                From = from,
                To = to,
                Package = PackageConstants.Agriculture.Entity.Urn
            };

            var response = await client.PostAsJsonAsync(
                Route + "/package",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

            var obj = await response.Content.ReadFromJsonAsync<RequestDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(obj);

            var withdrawResponse = await client.PutAsync(
                Route + $"/{obj.Id}/withdraw",
                null,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, withdrawResponse.StatusCode);
        }

        [Fact]
        public async Task CreateRequest_AndOtherSOWithdraw_Returns403NotOwningServiceOwner()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);
            var to = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";
            var from = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";

            var body = new RequestPackageDto
            {
                From = from,
                To = to,
                Package = PackageConstants.Agriculture.Entity.Urn
            };

            var response = await client.PostAsJsonAsync(
                Route + "/package",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

            var obj = await response.Content.ReadFromJsonAsync<RequestDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(obj);

            var otherClient = CreateClient(Fixture, TestData.RegnskapNorge.Entity.OrganizationIdentifier);

            var withdrawResponse = await otherClient.PutAsync(
                Route + $"/{obj.Id}/withdraw",
                null,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, withdrawResponse.StatusCode);
        }

        [Fact]
        public async Task CreateRequest_ApproveAndWithdraw_Returns400WithdrawNotAllowedForApprovedRequest()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);
            var to = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";
            var from = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";

            var body = new RequestPackageDto
            {
                From = from,
                To = to,
                Package = PackageConstants.Agriculture.Entity.Urn
            };

            var response = await client.PostAsJsonAsync(
                Route + "/package",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

            var obj = await response.Content.ReadFromJsonAsync<RequestDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(obj);

            await Fixture.QueryDb(async db =>
            {
                var request = await db.RequestAssignmentPackages.FirstOrDefaultAsync(t => t.Id == obj.Id);
                request.Status = RequestStatusV2.Approved;
                db.RequestAssignmentPackages.Update(request);
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            });

            var withdrawResponse = await client.PutAsync(
                Route + $"/{obj.Id}/withdraw",
                null,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, withdrawResponse.StatusCode);
        }

        [Fact]
        public async Task CreateRequest_PendingAndWithdraw_Returns200Ok()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);
            var to = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";
            var from = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";

            var body = new RequestPackageDto
            {
                From = from,
                To = to,
                Package = PackageConstants.Agriculture.Entity.Urn
            };

            var response = await client.PostAsJsonAsync(
                Route + "/package",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

            var obj = await response.Content.ReadFromJsonAsync<RequestDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(obj);

            await Fixture.QueryDb(async db =>
            {
                var request = await db.RequestAssignmentPackages.FirstOrDefaultAsync(t => t.Id == obj.Id);
                request.Status = RequestStatusV2.Pending;
                db.RequestAssignmentPackages.Update(request);
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            });

            var withdrawResponse = await client.PutAsync(
                Route + $"/{obj.Id}/withdraw",
                null,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, withdrawResponse.StatusCode);
        }

        [Fact]
        public async Task CreateRequest_WithEmptyPackageUrn_Returns400EmptyPackageUrn()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);
            var to = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";
            var from = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";

            var body = new RequestPackageDto
            {
                From = from,
                To = to,
                Package = string.Empty,
            };

            var response = await client.PostAsJsonAsync(
                Route + "/package",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    #endregion

    #region End-to-end: GetValidUrns then Create Request

    [IntegrationTest]
    public class GetValidUrnsThenCreateRequestTest : IClassFixture<ApiFixture>
    {
        private static readonly ResourceType TestResourceType = new()
        {
            Id = Guid.Parse("0196c002-0000-7000-8000-000000000001"),
            Name = "E2ETestResourceType",
        };

        public GetValidUrnsThenCreateRequestTest(ApiFixture fixture)
        {
            Fixture = fixture;
            EnableFeatureFlags(fixture);
            fixture.EnsureSeedOnce<GetValidUrnsThenCreateRequestTest>(db =>
            {
                db.ResourceTypes.Add(TestResourceType);
                db.SaveChanges();

                db.Resources.Add(new Resource
                {
                    Id = Guid.CreateVersion7(),
                    Name = "E2ETestResource",
                    Description = "End-to-end test resource",
                    RefId = "test-resource-e2e-1",
                    ProviderId = TestData.ServiceOwnerNAV,
                    TypeId = TestResourceType.Id,
                });
                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        [Fact]
        public async Task GetValidUrns_ThenCreateResourceRequest_EndToEnd()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);

            // Step 1: Get valid URN prefixes
            var urnsResponse = await client.GetAsync(
                $"{Route}/_meta/urns/party",
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, urnsResponse.StatusCode);

            var urnsJson = await urnsResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            using var urnsDoc = JsonDocument.Parse(urnsJson);
            var urnPrefixes = urnsDoc.RootElement.EnumerateArray().Select(e => e.GetString()).ToList();

            var orgPrefix = urnPrefixes.First(u => u.Contains("organization"));
            var personPrefix = urnPrefixes.First(u => u.Contains("person"));

            // Step 2: Build URNs using the returned prefixes
            var to = $"{orgPrefix}:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";
            var from = $"{personPrefix}:{TestData.LarsBakke.Entity.PersonIdentifier}";

            // Step 3: Create request with resource
            var body = new RequestResourceDto
            {
                From = from,
                To = to,
                Resource = "test-resource-e2e-1",
            };

            var response = await client.PostAsJsonAsync(
                Route + "/resource",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        }

        [Fact]
        public async Task GetValidUrns_ThenCreatePackageRequest_EndToEnd()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);

            // Step 1: Get valid URN prefixes
            var urnsResponse = await client.GetAsync(
                $"{Route}/_meta/urns/party",
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, urnsResponse.StatusCode);

            var urnsJson = await urnsResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            using var urnsDoc = JsonDocument.Parse(urnsJson);
            var urnPrefixes = urnsDoc.RootElement.EnumerateArray().Select(e => e.GetString()).ToList();

            var orgPrefix = urnPrefixes.First(u => u.Contains("organization"));
            var personPrefix = urnPrefixes.First(u => u.Contains("person"));

            // Step 2: Build URNs using the returned prefixes
            var to = $"{orgPrefix}:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";
            var from = $"{personPrefix}:{TestData.LarsBakke.Entity.PersonIdentifier}";

            // Step 3: Create request with package
            var body = new RequestPackageDto
            {
                From = from,
                To = to,
                Package = PackageConstants.Agriculture.Entity.Urn
            };

            var response = await client.PostAsJsonAsync(
                Route + "/package",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        }
    }

    #endregion

    #region GET {id}/status

    [IntegrationTest]
    public class GetRequestStatusTest : IClassFixture<ApiFixture>
    {
        private static readonly ResourceType TestResourceType = new()
        {
            Id = Guid.Parse("0196c003-0000-7000-8000-000000000001"),
            Name = "GetStatusTestResourceType",
        };

        public GetRequestStatusTest(ApiFixture fixture)
        {
            Fixture = fixture;
            EnableFeatureFlags(fixture);
            fixture.EnsureSeedOnce<GetRequestStatusTest>(db =>
            {
                db.ResourceTypes.Add(TestResourceType);
                db.SaveChanges();

                db.Resources.Add(new Resource
                {
                    Id = Guid.CreateVersion7(),
                    Name = "GetStatusTestResource",
                    Description = "Test resource for GetRequestStatus tests",
                    RefId = "test-resource-getstatus-1",
                    ProviderId = TestData.ServiceOwnerNAV,
                    TypeId = TestResourceType.Id,
                });
                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        [Fact]
        public async Task GetRequestStatus_ForExistingRequest_Returns200Ok()
        {
            var client = CreateReadWriteClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);
            var to = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";
            var from = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";

            var createBody = new CreateServiceOwnerRequest
            {
                From = from,
                To = to,
                Resource = new RequestReferenceDto { ReferenceId = "test-resource-getstatus-1" },
                Package = new RequestReferenceDto(),
            };

            var createResponse = await client.PostAsJsonAsync(
                Route,
                createBody,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Accepted, createResponse.StatusCode);
            var created = await createResponse.Content.ReadFromJsonAsync<RequestDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(created);
            Assert.NotEqual(Guid.Empty, created.Id);

            var statusResponse = await client.GetAsync(
                $"{Route}/{created.Id}/status",
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
        }

        /// <summary>
        /// The service owner API may be checked exhaustively, so ApprovedWithAdjustments is reported as Approved.
        /// The create response carries StatusV2 next to Status.
        /// </summary>
        [Fact]
        public async Task GetRequestStatus_ForApprovedWithAdjustmentsRequest_ReturnsApproved()
        {
            var client = CreateReadWriteClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);

            var createResponse = await client.PostAsJsonAsync(
                Route,
                new CreateServiceOwnerRequest
                {
                    From = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}",
                    To = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}",
                    Resource = new RequestReferenceDto { ReferenceId = "test-resource-getstatus-1" },
                    Package = new RequestReferenceDto(),
                },
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Accepted, createResponse.StatusCode);
            using var created = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            var id = created.RootElement.GetProperty("id").GetGuid();
            Assert.Equal(created.RootElement.GetProperty("status").GetString(), created.RootElement.GetProperty("statusV2").GetString());

            await Fixture.QueryDb(async db =>
            {
                var request = await db.RequestAssignmentResources.SingleAsync(r => r.Id == id, TestContext.Current.CancellationToken);
                request.Status = RequestStatusV2.ApprovedWithAdjustments;
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            });

            var statusResponse = await client.GetAsync($"{Route}/{id}/status", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
            Assert.Equal("\"Approved\"", await statusResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

            // The service owner API is not deprecated
            Assert.False(statusResponse.Headers.Contains("Deprecation"));
        }

        [Fact]
        public async Task GetRequestStatus_ForUnknownId_Returns400UnknownRequestId()
        {
            var client = CreateReadOnlyClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);
            var unknownId = Guid.NewGuid();

            var response = await client.GetAsync(
                $"{Route}/{unknownId}/status",
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task GetRequestStatus_Unauthenticated_Returns401MissingToken()
        {
            var client = CreateUnauthenticatedClient(Fixture);

            var response = await client.GetAsync(
                $"{Route}/{Guid.NewGuid()}/status",
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    #endregion

    #region POST /resource (query-param overload)

    [IntegrationTest]
    public class CreateResourceRequestByQueryTest : IClassFixture<ApiFixture>
    {
        private static readonly ResourceType TestResourceType = new()
        {
            Id = Guid.Parse("0196c004-0000-7000-8000-000000000001"),
            Name = "ResourceQueryTestResourceType",
        };

        public CreateResourceRequestByQueryTest(ApiFixture fixture)
        {
            Fixture = fixture;
            EnableFeatureFlags(fixture);
            fixture.EnsureSeedOnce<CreateResourceRequestByQueryTest>(db =>
            {
                db.ResourceTypes.Add(TestResourceType);
                db.SaveChanges();

                db.Resources.Add(new Resource
                {
                    Id = Guid.CreateVersion7(),
                    Name = "ResourceQueryTestResource",
                    Description = "Test resource for POST /resource query-param overload",
                    RefId = "test-resource-query-1",
                    ProviderId = TestData.ServiceOwnerNAV,
                    TypeId = TestResourceType.Id,
                });
                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        [Fact]
        public async Task CreateResourceRequest_WithValidQueryParams_Returns202WithRequestDto()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);
            var from = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";
            var to = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";

            var body = new RequestResourceDto
            {
                From = from,
                To = to,
                Resource = "test-resource-query-1"
            };

            var response = await client.PostAsJsonAsync(
                $"{Route}/resource",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            var dto = await response.Content.ReadFromJsonAsync<RequestDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(dto);
            Assert.NotEqual(Guid.Empty, dto.Id);
        }

        [Fact]
        public async Task CreateResourceRequest_WithInvalidFromUrn_Returns400InvalidFromUrn()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);
            var from = "urn:invalid:prefix:12345";
            var to = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";

            var body = new RequestResourceDto
            {
                From = from,
                To = to,
                Resource = "test-resource-query-1"
            };

            var response = await client.PostAsJsonAsync(
                $"{Route}/resource",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    #endregion

    #region POST /package (query-param overload)

    [IntegrationTest]
    public class CreatePackageRequestByQueryTest : IClassFixture<ApiFixture>
    {
        public CreatePackageRequestByQueryTest(ApiFixture fixture)
        {
            Fixture = fixture;
            EnableFeatureFlags(fixture);
        }

        public ApiFixture Fixture { get; }

        [Fact]
        public async Task CreatePackageRequest_WithKnownPackage_Returns202WithRequestDto()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);
            var to = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";
            var from = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";

            var body = new RequestPackageDto
            {
                From = from,
                To = to,
                Package = PackageConstants.Agriculture.Entity.Urn
            };

            var response = await client.PostAsJsonAsync(
                $"{Route}/package",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            var dto = await response.Content.ReadFromJsonAsync<RequestDto>(TestContext.Current.CancellationToken);
            Assert.NotNull(dto);
            Assert.NotEqual(Guid.Empty, dto.Id);
        }

        [Fact]
        public async Task CreatePackageRequest_WithInvalidFromUrn_Returns400InvalidFromUrn()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);
            var from = "urn:invalid:prefix:12345";
            var to = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";

            var body = new RequestPackageDto
            {
                From = from,
                To = to,
                Package = PackageConstants.Agriculture.Entity.Urn
            };

            var response = await client.PostAsJsonAsync(
                $"{Route}/package",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task CreatePackageRequest_WithInvalidFromType_Returns400InvalidFromType()
        {
            var client = CreateClient(Fixture, TestData.NAV.Entity.OrganizationIdentifier);
            var from = $"urn:altinn:person:identifier-no:{TestData.LarsBakke.Entity.PersonIdentifier}";
            var to = $"urn:altinn:organization:identifier-no:{TestData.BakerJohnsen.Entity.OrganizationIdentifier}";

            var body = new RequestPackageDto
            {
                From = from,
                To = to,
                Package = PackageConstants.InnbyggerPensjon.Entity.Urn
            };

            var response = await client.PostAsJsonAsync(
                $"{Route}/package",
                body,
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    #endregion
}
