using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Altinn.AccessManagement.Api.Enduser.Controllers;
using Altinn.AccessManagement.Core.Constants;
using Altinn.AccessManagement.Core.Models;
using Altinn.AccessManagement.TestUtils;
using Altinn.AccessManagement.TestUtils.Fixtures;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.Authorization.Api.Contracts.AccessManagement;

namespace Altinn.AccessManagement.Enduser.Api.Tests.Integration.Controllers;

/// <summary>
/// Tests that self-identified users can read their own connections through the connections controller.
/// </summary>
public partial class ConnectionsControllerTest
{
    /// <summary>
    /// Tests for <see cref="ConnectionsController.GetConnections"/> and <see cref="ConnectionsController.GetPackages"/>
    /// where the party is a self-identified user.
    /// </summary>
    /// <remarks>
    /// Seed Data:
    /// - A legacy self-identified user (SI) and an ID-porten e-mail user (SI_EMAIL) on their own parties
    /// - The legacy user is connected to the e-mail user with the self-registered user role (SELN)
    /// - Both users hold the SELN role for themselves
    /// </remarks>
    [IntegrationTest]
    [Collection(ConnectionsReadOnlyCollection.Name)]
    public class GetConnectionsSelfIdentified
    {
        private static readonly Guid LegacySelfIdentifiedUser = Guid.Parse("0196b200-0000-7000-8000-000000000001");
        private static readonly Guid EmailSelfIdentifiedUser = Guid.Parse("0196b200-0000-7000-8000-000000000002");

        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        public GetConnectionsSelfIdentified(ApiFixture fixture)
        {
            Fixture = fixture;
            Fixture.EnsureSeedOnce<GetConnectionsSelfIdentified>(db =>
            {
                db.Entities.AddRange(
                    new Entity()
                    {
                        Id = LegacySelfIdentifiedUser,
                        Name = "Sigrid Selvidentifisert",
                        TypeId = EntityTypeConstants.SelfIdentified,
                        VariantId = EntityVariantConstants.SI,
                        RefId = "sigrid.selvidentifisert",
                        Username = "sigrid.selvidentifisert",
                    },
                    new Entity()
                    {
                        Id = EmailSelfIdentifiedUser,
                        Name = "Sigrid Selvidentifisert",
                        TypeId = EntityTypeConstants.SelfIdentified,
                        VariantId = EntityVariantConstants.SI_EMAIL,
                        RefId = "epost:sigrid.selvidentifisert@example.com",
                        Username = "epost:sigrid.selvidentifisert@example.com",
                        EmailIdentifier = "sigrid.selvidentifisert@example.com",
                    });

                db.SaveChanges();

                db.Assignments.Add(new Assignment()
                {
                    FromId = LegacySelfIdentifiedUser,
                    ToId = EmailSelfIdentifiedUser,
                    RoleId = RoleConstants.SelfRegisteredUser,
                });

                db.Assignments.Add(new Assignment()
                {
                    FromId = EmailSelfIdentifiedUser,
                    ToId = EmailSelfIdentifiedUser,
                    RoleId = RoleConstants.SelfRegisteredUser,
                });

                db.Assignments.Add(new Assignment()
                {
                    FromId = LegacySelfIdentifiedUser,
                    ToId = LegacySelfIdentifiedUser,
                    RoleId = RoleConstants.SelfRegisteredUser,
                });

                db.SaveChanges();
            });
        }

        public ApiFixture Fixture { get; }

        private HttpClient CreateClient(Guid partyUuid, params string[] scopes)
        {
            var client = Fixture.Server.CreateClient();
            var token = TestTokenGenerator.CreateToken(new ClaimsIdentity("mock"), claims =>
            {
                claims.Add(new Claim(AltinnCoreClaimTypes.PartyUuid, partyUuid.ToString()));
                claims.Add(new Claim("scope", string.Join(" ", scopes)));
            });
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
            return client;
        }

        /// <summary>
        /// The e-mail user lists the connections it receives and sees both its own SELN role and the connected legacy user.
        /// </summary>
        [Fact]
        public async Task ListConnections_AsSelfIdentifiedUserFromOthers_Returns200WithOwnAndConnectedLegacyUser()
        {
            var client = CreateClient(EmailSelfIdentifiedUser, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_FROMOTHERS_READ);

            var response = await client.GetAsync($"{Route}?party={EmailSelfIdentifiedUser}&to={EmailSelfIdentifiedUser}", TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Response body: {data}");

            var result = JsonSerializer.Deserialize<PaginatedResult<ConnectionDto>>(data, JsonOptions);

            var own = Assert.Single(result.Items, c => c.Party.Id == EmailSelfIdentifiedUser);
            Assert.Contains(own.Roles, r => r.Id == RoleConstants.SelfRegisteredUser.Id);

            var legacy = Assert.Single(result.Items, c => c.Party.Id == LegacySelfIdentifiedUser);
            Assert.Contains(legacy.Roles, r => r.Id == RoleConstants.SelfRegisteredUser.Id);
        }

        /// <summary>
        /// The legacy user lists the connections it gives and sees both its own SELN role and the e-mail user it is connected to.
        /// </summary>
        [Fact]
        public async Task ListConnections_AsSelfIdentifiedUserToOthers_Returns200WithOwnAndConnectedEmailUser()
        {
            var client = CreateClient(LegacySelfIdentifiedUser, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_TOOTHERS_READ);

            var response = await client.GetAsync($"{Route}?party={LegacySelfIdentifiedUser}&from={LegacySelfIdentifiedUser}", TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Response body: {data}");

            var result = JsonSerializer.Deserialize<PaginatedResult<ConnectionDto>>(data, JsonOptions);

            var own = Assert.Single(result.Items, c => c.Party.Id == LegacySelfIdentifiedUser);
            Assert.Contains(own.Roles, r => r.Id == RoleConstants.SelfRegisteredUser.Id);

            Assert.Contains(result.Items, c => c.Party.Id == EmailSelfIdentifiedUser);
        }

        /// <summary>
        /// The e-mail user lists access packages received from the connected legacy user. There are none, but the
        /// self-identified parties are accepted.
        /// </summary>
        [Fact]
        public async Task GetPackages_AsSelfIdentifiedUserFromOthers_Returns200()
        {
            var client = CreateClient(EmailSelfIdentifiedUser, AuthzConstants.SCOPE_ENDUSER_CONNECTIONS_FROMOTHERS_READ);

            var response = await client.GetAsync($"{Route}/accesspackages?party={EmailSelfIdentifiedUser}&from={LegacySelfIdentifiedUser}&to={EmailSelfIdentifiedUser}", TestContext.Current.CancellationToken);

            var data = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected OK but got {response.StatusCode}. Response body: {data}");
        }
    }
}
