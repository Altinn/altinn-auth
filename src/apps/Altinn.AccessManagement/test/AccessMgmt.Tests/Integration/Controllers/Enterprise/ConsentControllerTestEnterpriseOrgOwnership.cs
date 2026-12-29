using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Altinn.AccessManagement.Tests.Fixtures;
using Altinn.AccessManagement.Tests.Moqdata;
using Altinn.AccessManagement.Tests.Util;
using Altinn.Authorization.Api.Contracts.Consent;
using Altinn.Authorization.Api.Contracts.Register;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Altinn.AccessManagement.Tests.Integration.Controllers.Enterprise;

/// <summary>
/// A token with altinn:consentrequests.org may only create consent requests for resources that the
/// consumer owns, whoever the recipient is and whatever other scopes the token has (#2094).
/// </summary>
/// <remarks>
/// The consent fixture uses <c>PdpPermitMock</c>, which permits every request, so these tests cover
/// ownership only. A PDP deny for an owned resource is not covered here.
/// </remarks>
[IntegrationTest]
[Collection(ConsentDbCollection.Name)]
public class ConsentControllerTestEnterpriseOrgOwnership
{
    private const string CreateUrl = "/accessmanagement/api/v1/enterprise/consentrequests/";
    private const string OrgScope = "altinn:consentrequests.org";
    private const string WriteScope = "altinn:consentrequests.write";

    // ttd_inntektsopplysninger is owned by OwnerOrg, consent_owned_by_other_org by OtherOwnerOrg,
    // and consent_without_owner has no owner.
    private const string OwnedResource = "ttd_inntektsopplysninger";
    private const string OtherOwnersResource = "consent_owned_by_other_org";
    private const string ResourceWithoutOwner = "consent_without_owner";

    private const string OwnerOrg = "991825827";
    private const string OtherOwnerOrg = "810418192";
    private const string RecipientOrg = "810419512";
    private const string Person = "01025161013";

    private readonly ConsentApiFixture _fixture;

    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public ConsentControllerTestEnterpriseOrgOwnership(ConsentApiFixture fixture)
    {
        _fixture = fixture;
        MockParyRepositoryPopulator.SetupMockPartyRepository(_fixture.AmPartyRepository);
    }

    [Fact]
    public async Task CreateRequest_OrgScope_OtherRecipient_ResourceOwnedByOther_Returns403AndStoresNothing()
    {
        Guid id = Guid.CreateVersion7();

        HttpResponseMessage response = await Post(OrgToken(OwnerOrg, OrgScope), BuildRequest(id, RecipientOrg, OtherOwnersResource));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertNothingStored(id);
    }

    [Fact]
    public async Task CreateRequest_OrgScope_SelfAsRecipient_ResourceOwnedByOther_Returns403AndStoresNothing()
    {
        Guid id = Guid.CreateVersion7();

        HttpResponseMessage response = await Post(OrgToken(OwnerOrg, OrgScope), BuildRequest(id, OwnerOrg, OtherOwnersResource));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertNothingStored(id);
    }

    [Theory]
    [InlineData(OwnedResource, OtherOwnersResource)]
    [InlineData(OtherOwnersResource, OwnedResource)]
    public async Task CreateRequest_OrgScope_OneResourceOwnedByOther_Returns403InEitherOrder(string first, string second)
    {
        Guid id = Guid.CreateVersion7();

        HttpResponseMessage response = await Post(OrgToken(OwnerOrg, OrgScope), BuildRequest(id, RecipientOrg, first, second));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertNothingStored(id);
    }

    [Theory]
    [InlineData(OwnerOrg)]
    [InlineData(RecipientOrg)]
    public async Task CreateRequest_OrgAndWriteScope_ResourceOwnedByOther_Returns403(string recipient)
    {
        Guid id = Guid.CreateVersion7();

        HttpResponseMessage response = await Post(OrgToken(OwnerOrg, $"{WriteScope} {OrgScope}"), BuildRequest(id, recipient, OtherOwnersResource));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertNothingStored(id);
    }

    [Fact]
    public async Task CreateRequest_OrgScope_ResourceWithoutOwner_Returns403AndStoresNothing()
    {
        Guid id = Guid.CreateVersion7();

        HttpResponseMessage response = await Post(OrgToken(OwnerOrg, OrgScope), BuildRequest(id, RecipientOrg, ResourceWithoutOwner));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertNothingStored(id);
    }

    [Fact]
    public async Task CreateRequest_OrgScope_SupplierOwnsResourceButConsumerDoesNot_Returns403()
    {
        // The supplier owns the resource, the consumer does not. Ownership follows the consumer.
        Guid id = Guid.CreateVersion7();
        string token = PrincipalUtil.GetOrgToken(null, RecipientOrg, OrgScope, OtherOwnerOrg);

        HttpResponseMessage response = await Post(token, BuildRequest(id, OwnerOrg, OtherOwnersResource));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertNothingStored(id);
    }

    [Theory]
    [InlineData(OrgScope, OwnerOrg)]
    [InlineData(OrgScope, RecipientOrg)]
    [InlineData($"{WriteScope} {OrgScope}", OwnerOrg)]
    [InlineData($"{WriteScope} {OrgScope}", RecipientOrg)]
    public async Task CreateRequest_OrgScope_OwnResource_Returns201(string scope, string recipient)
    {
        Guid id = Guid.CreateVersion7();

        HttpResponseMessage response = await Post(OrgToken(OwnerOrg, scope), BuildRequest(id, recipient, OwnedResource));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task CreateRequest_WriteScopeOnly_SelfAsRecipient_ResourceOwnedByOther_Returns201()
    {
        // Without .org there is no ownership requirement: an enterprise may ask for consent to
        // another organization's resource for its own use, when the policy allows it.
        Guid id = Guid.CreateVersion7();

        HttpResponseMessage response = await Post(OrgToken(OwnerOrg, WriteScope), BuildRequest(id, OwnerOrg, OtherOwnersResource));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    /// <summary>
    /// Proves that no request with the id was stored: creating it again as the owner of an owned
    /// resource gives 201. A stored request would give 200 (already exists) or 400 (id in use).
    /// </summary>
    private async Task AssertNothingStored(Guid id)
    {
        HttpResponseMessage response = await Post(OrgToken(OwnerOrg, OrgScope), BuildRequest(id, RecipientOrg, OwnedResource));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static string OrgToken(string orgNumber, string scope) =>
        PrincipalUtil.GetOrgToken(null, orgNumber, scope);

    private static ConsentRequestDto BuildRequest(Guid id, string recipientOrg, params string[] resources) => new()
    {
        Id = id,
        From = ConsentPartyUrn.PersonId.Create(PersonIdentifier.Parse(Person)),
        To = ConsentPartyUrn.OrganizationId.Create(OrganizationNumber.Parse(recipientOrg)),
        ValidTo = DateTimeOffset.UtcNow.AddDays(1),
        ConsentRights = resources.Select(resource => new ConsentRightDto
        {
            Action = ["read"],
            Resource = [new ConsentResourceAttributeDto { Type = "urn:altinn:resource", Value = resource }],
            Metadata = new Dictionary<string, string> { { "INNTEKTSAAR", "2025" } },
        }).ToList(),
        RedirectUrl = "https://www.example.org",
    };

    private async Task<HttpResponseMessage> Post(string token, ConsentRequestDto request)
    {
        HttpClient client = _fixture.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        StringContent content = new(JsonSerializer.Serialize(request, _jsonOptions), Encoding.UTF8, "application/json");
        return await client.PostAsync(CreateUrl, content, TestContext.Current.CancellationToken);
    }
}
