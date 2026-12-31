using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Altinn.ResourceRegistry.Tests.Utils;
using Microsoft.AspNetCore.Mvc;
using Altinn.ResourceRegistry.Core.Enums;
using Altinn.ResourceRegistry.Core.Models;
using Altinn.ResourceRegistry.Core.ServiceOwners;
using Altinn.ResourceRegistry.Core.Services;
using Altinn.ResourceRegistry.Models;
using System.Net.Http.Json;
using Altinn.ResourceRegistry.Controllers;
using Altinn.ResourceRegistry.TestUtils;
using Microsoft.Extensions.DependencyInjection;
using Altinn.ResourceRegistry.Core;
using Altinn.ResourceRegistry.Tests.Mocks;
using Altinn.ResourceRegistry.Core.Services.Interfaces;
using Microsoft.Extensions.Caching.Hybrid;
using Moq;

namespace Altinn.ResourceRegistry.Tests
{
    public class ResourceControllerTest(DbFixture dbFixture, WebApplicationFixture webApplicationFixture)
        : WebApplicationTests(dbFixture, webApplicationFixture)
    {
        private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.AddSingleton<IResourceRegistryRepository, RegisterResourceRepositoryMock>();
            services.AddSingleton<IApplications, ApplicationsClientMock>();

            base.ConfigureTestServices(services);
        }

        [Fact]
        public async Task GetResource_altinn_access_management_OK()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/Resource/altinn_access_management";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
            {
            };

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
            ServiceResource? resource = JsonSerializer.Deserialize<ServiceResource>(responseContent, new System.Text.Json.JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) as ServiceResource;

            Assert.NotNull(resource);
            Assert.Equal("altinn_access_management", resource.Identifier);
        }

        [Fact]
        public async Task GetResourceChanges_Paginates()
        {
            var client = CreateClient();

            HttpResponseMessage response = await client.GetAsync("resourceregistry/api/v1/resource/changes?limit=2", CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Paginated<ResourceChange>? changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);

            Assert.NotNull(changes);
            Assert.Equal(2, changes.Items.Count());
            Assert.Equal("first", changes.Items.First().ResourceId);
            Assert.Equal("second", changes.Items.Last().ResourceId);
            Assert.NotNull(changes.Links.Next);
            Assert.Contains("?token=", changes.Links.Next);
            Assert.Contains("&limit=2", changes.Links.Next);

            Assert.True(Uri.TryCreate(changes.Links.Next, UriKind.Absolute, out Uri? nextUri));
            Assert.NotNull(nextUri);
            response = await client.GetAsync(nextUri.PathAndQuery, CancellationToken);
            changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);

            Assert.NotNull(changes);
            Assert.Single(changes.Items);
            Assert.Equal("third", changes.Items.First().ResourceId);

            // The last page with items still links on, so the consumer keeps its position
            Assert.True(Uri.TryCreate(changes.Links.Next, UriKind.Absolute, out nextUri));
            Assert.NotNull(nextUri);
            response = await client.GetAsync(nextUri.PathAndQuery, CancellationToken);
            changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);

            Assert.NotNull(changes);
            Assert.Empty(changes.Items);
            Assert.Null(changes.Links.Next);
        }

        [Fact]
        public async Task GetResourceChanges_InvalidLimit_ReturnsValidationProblem()
        {
            var client = CreateClient();

            HttpResponseMessage response = await client.GetAsync("resourceregistry/api/v1/resource/changes?limit=1001", CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task GetResource_app_skd_flyttemelding_OK()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/Resource/app_skd_flyttemelding";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
            {
            };

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
            ServiceResource? resource = JsonSerializer.Deserialize<ServiceResource>(responseContent, new System.Text.Json.JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) as ServiceResource;

            Assert.NotNull(resource);
            Assert.Equal("app_skd_flyttemelding", resource.Identifier);
        }

        [Fact]
        public async Task GetResource_app_nav_flyttemelding_NotFound()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/Resource/app_nav_flyttemelding";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
            {
            };

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task GetResource_app_not_in_registry_resolved_directly_from_storage_OK()
        {
            // app_skd_cluster-test is not registered as a resource (no file under Data/Resources), so the
            // direct DB lookup misses. It must be resolved directly from application storage rather than the
            // cached resource list, proving a freshly published app is returned immediately.
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/Resource/app_skd_cluster-test";

            HttpResponseMessage response = await client.GetAsync(requestUri, CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
            ServiceResource? resource = JsonSerializer.Deserialize<ServiceResource>(responseContent, new System.Text.Json.JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

            Assert.NotNull(resource);
            Assert.Equal("app_skd_cluster-test", resource.Identifier);
            Assert.Equal(ResourceType.AltinnApp, resource.ResourceType);
        }

        [Fact]
        public async Task Test_Nav_Get()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/Resource/nav_tiltakAvtaleOmArbeidstrening";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
            {
            };

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
            ServiceResource? resource = JsonSerializer.Deserialize<ServiceResource>(responseContent, new System.Text.Json.JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) as ServiceResource;

            Assert.NotNull(resource);
            Assert.NotNull(resource.Identifier);
            Assert.Equal("nav_tiltakAvtaleOmArbeidstrening", resource.Identifier);
        }

        [Fact]
        public async Task Search_Get()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/Resource/Search?Id=altinn";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
            {
            };

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
            List<ServiceResource>? resource = JsonSerializer.Deserialize<List<ServiceResource>>(responseContent, new System.Text.Json.JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) as List<ServiceResource>;

            Assert.NotNull(resource);
            Assert.Equal(3, resource.Count);
        }

        [Fact]
        public async Task ResourceList()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/Resource/resourcelist";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
            {
            };

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
            List<ServiceResource>? resource = JsonSerializer.Deserialize<List<ServiceResource>>(responseContent, new System.Text.Json.JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) as List<ServiceResource>;

            Assert.NotNull(resource);
            Assert.Equal(142, resource.Count);
        }

        [Fact]
        public async Task GetResourceList_SecondCall_IsServedFromCache()
        {
            // Arrange
            var cancellationToken = CancellationToken.None;

            var repository = new Mock<IResourceRegistryRepository>();
            repository.Setup(r => r.Search(It.IsAny<ResourceSearch>(), It.IsAny<bool>(), It.IsAny<CancellationToken>())).ReturnsAsync(new List<ServiceResource> { new ServiceResource { Identifier = "test_resource" } });

            var serviceOwners = new Mock<IServiceOwnerService>();
            serviceOwners.Setup(s => s.GetServiceOwners(It.IsAny<CancellationToken>())).ReturnsAsync(ServiceOwnerLookup.Empty);

            var service = new ResourceRegistryService(repository.Object, Mock.Of<IPolicyRepository>(), Mock.Of<IApplications>(), serviceOwners.Object, CreateHybridCache());

            // Act – two identical calls. includeApps:false isolates the cached inner list.
            var first = await service.GetResourceList(includeApps: false, includeExpired: false, includeMigratedApps: false, cancellationToken: cancellationToken);
            var second = await service.GetResourceList(includeApps: false, includeExpired: false, includeMigratedApps: false, cancellationToken: cancellationToken);

            // Assert – repository was hit once; second call came from the cache.
            repository.Verify(r => r.Search(It.IsAny<ResourceSearch>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Once);

            Assert.Single(first);
            Assert.Single(second);
        }

        private static HybridCache CreateHybridCache()
        {
            var services = new ServiceCollection();
            services.AddHybridCache();
            return services.BuildServiceProvider().GetRequiredService<HybridCache>();
        }

        [Fact]
        public async Task ResourceList_NoApps()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/Resource/resourcelist?includeApps=false";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
            {
            };

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
            List<ServiceResource>? resource = JsonSerializer.Deserialize<List<ServiceResource>>(responseContent, new System.Text.Json.JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) as List<ServiceResource>;

            Assert.NotNull(resource);
            Assert.Equal(16, resource.Count);
        }

        [Fact]
        public async Task ResourceList_NoAltinn2()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/Resource/resourcelist";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
            {
            };

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
            List<ServiceResource>? resource = JsonSerializer.Deserialize<List<ServiceResource>>(responseContent, new System.Text.Json.JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) as List<ServiceResource>;

            Assert.NotNull(resource);
            Assert.Equal(142, resource.Count);
        }

        [Fact]
        public async Task ResourceList_NoAltinn2AndNoApps()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/Resource/resourcelist?includeApps=false";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
            {
            };

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
            List<ServiceResource>? resource = JsonSerializer.Deserialize<List<ServiceResource>>(responseContent, new System.Text.Json.JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) as List<ServiceResource>;

            Assert.NotNull(resource);
            Assert.Equal(16, resource.Count);
        }

        [Fact]
        public async Task ResourceList_IncludeMigratedApps()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/Resource/resourcelist?includeApps=true&includeMigratedApps=true";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
            {
            };

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
            List<ServiceResource>? resource = JsonSerializer.Deserialize<List<ServiceResource>>(responseContent, new System.Text.Json.JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) as List<ServiceResource>;

            Assert.NotNull(resource);
            Assert.Equal(144, resource.Count);
            Assert.Contains(resource, r => r.Identifier == "app_ssb_a1-1021-7048:1");
            Assert.Contains(resource, r => r.Identifier == "app_skd_a2-4223-160201");
        }

        [Fact]
        public async Task ResourceList_AppPublishedToResourceRegistry_NoDuplicate()
        {
            // This test verifies issue #735 fix: Apps published to Resource Registry should not appear twice
            // Test setup: app_ttd_bli-tjenesteeier exists in both Storage (applications.json) and Resource Registry (test data)
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/Resource/resourcelist?includeApps=true";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri);
            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
            List<ServiceResource>? resources = JsonSerializer.Deserialize<List<ServiceResource>>(responseContent, new System.Text.Json.JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

            Assert.NotNull(resources);

            // Verify the app appears only once in the list
            var appResources = resources.Where(r => r.Identifier == "app_ttd_bli-tjenesteeier").ToList();
            Assert.Single(appResources);

            var appResource = appResources.First();

            // Verify it's the Resource Registry version (has proper metadata)
            Assert.NotNull(appResource.Description);
            Assert.True(appResource.Description.ContainsKey("nb"));
            Assert.Equal("Søknad om å bli tjenesteeier i Altinn", appResource.Description["nb"]);

            // Verify authorization reference uses org/app format (not resource format)
            Assert.NotNull(appResource.AuthorizationReference);
            Assert.Equal(2, appResource.AuthorizationReference.Count);
            Assert.Contains(appResource.AuthorizationReference, a => a.Id == "urn:altinn:org" && a.Value == "ttd");
            Assert.Contains(appResource.AuthorizationReference, a => a.Id == "urn:altinn:app" && a.Value == "bli-tjenesteeier");

            // Verify ResourceType is AltinnApp
            Assert.Equal(ResourceType.AltinnApp, appResource.ResourceType);
        }

        [Fact]
        public async Task CreateResource_WithErrors()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "superdupertjenestene",
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                }
            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);

            ValidationProblemDetails? errordetails = JsonSerializer.Deserialize<ValidationProblemDetails>(responseContent, new System.Text.Json.JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) as ValidationProblemDetails;

            Assert.NotNull(errordetails);

            Assert.Equal(3, errordetails.Errors.Count);
        }

        [Fact]
        public async Task CreateAppResource_WithErrors()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "invalid_identifier_testapp",
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.AltinnApp,
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);

            ValidationProblemDetails? errordetails = JsonSerializer.Deserialize<ValidationProblemDetails>(responseContent, new System.Text.Json.JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) as ValidationProblemDetails;

            Assert.NotNull(errordetails);

            Assert.Equal(2, errordetails.Errors.Count);
            Assert.Contains(errordetails.Errors, e => e.Key == "Identifier");
            Assert.Contains(errordetails.Errors, e => e.Key == "ResourceReferences");
        }

        [Fact]
        public async Task CreateAppResource_WithEmptyOrgCode()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "app_skd_flyttemelding",
                HasCompetentAuthority = new CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "", // Empty orgcode, should be "skd"
                },
                ResourceType = ResourceType.AltinnApp,
                ResourceReferences = new()
                {
                    new ()
                    {
                        ReferenceSource = ReferenceSource.Altinn3,
                        ReferenceType = ReferenceType.ApplicationId,
                        Reference = "skd/flyttemelding"
                    }
                },
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);

            ValidationProblemDetails? errordetails = JsonSerializer.Deserialize<ValidationProblemDetails>(responseContent, new JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) as ValidationProblemDetails;

            Assert.NotNull(errordetails);

            Assert.Equal(2, errordetails.Errors.Count);
            Assert.Contains(errordetails.Errors, e => e.Key == "HasCompetentAuthority.Organization");
            Assert.Contains(errordetails.Errors, e => e.Key == "ResourceReferences");
        }

        [Fact]
        public async Task CreateAppResource_WithWrongOrgNr()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "app_skd_flyttemelding",
                HasCompetentAuthority = new CompetentAuthority()
                {
                    Organization = "994598759", // Wrong orgnr, should be "974761076"
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.AltinnApp,
                ResourceReferences = new()
                {
                    new ()
                    {
                        ReferenceSource = ReferenceSource.Altinn3,
                        ReferenceType = ReferenceType.ApplicationId,
                        Reference = "skd/flyttemelding"
                    }
                },
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);

            ValidationProblemDetails? errordetails = JsonSerializer.Deserialize<ValidationProblemDetails>(responseContent, new JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) as ValidationProblemDetails;

            Assert.NotNull(errordetails);
            Assert.Single(errordetails.Errors);
            Assert.Contains(errordetails.Errors, e => e.Key == "HasCompetentAuthority.Organization");
        }

        [Fact]
        public async Task CreateAppResource_WithEmptyOrgNr()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "app_skd_flyttemelding",
                HasCompetentAuthority = new CompetentAuthority()
                {
                    Organization = "", // Empty orgnr, should be "974761076"
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.AltinnApp,
                ResourceReferences = new()
                {
                    new ()
                    {
                        ReferenceSource = ReferenceSource.Altinn3,
                        ReferenceType = ReferenceType.ApplicationId,
                        Reference = "skd/flyttemelding"
                    }
                },
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);

            ValidationProblemDetails? errordetails = JsonSerializer.Deserialize<ValidationProblemDetails>(responseContent, new JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }) as ValidationProblemDetails;

            Assert.NotNull(errordetails);
            Assert.Single(errordetails.Errors);
            Assert.Contains(errordetails.Errors, e => e.Key == "HasCompetentAuthority.Organization");
        }


        [Fact]
        public async Task CreateAppResource_WithValidIdentifier()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "app_skd_flyttemelding",
                HasCompetentAuthority = new CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.AltinnApp,
                ResourceReferences = new()
                {
                    new ()
                    {
                        ReferenceSource = ReferenceSource.Altinn3,
                        ReferenceType = ReferenceType.ApplicationId,
                        Reference = "skd/flyttemelding"
                    }
                },
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.True(response.IsSuccessStatusCode);
        }

        [Fact]
        public async Task CreateMigratedAppResource_WithValidIdentifier()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "app_skd_a2-1234-1",
                HasCompetentAuthority = new CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.MigratedApp,
                ResourceReferences = new()
                {
                    new ()
                    {
                        ReferenceSource = ReferenceSource.Altinn3,
                        ReferenceType = ReferenceType.ApplicationId,
                        Reference = "skd/a2-1234-1"
                    }
                },
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.True(response.IsSuccessStatusCode);
        }

        [Fact]
        public async Task CreateMigratedAltinn1App_WithValidIdentifier()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "app_skd_a1-1234-1:1",
                HasCompetentAuthority = new CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.MigratedApp,
                ResourceReferences = new()
                {
                    new ()
                    {
                        ReferenceSource = ReferenceSource.Altinn3,
                        ReferenceType = ReferenceType.ApplicationId,
                        Reference = "skd/a1-1234-1:1"
                    }
                },
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.True(response.IsSuccessStatusCode);
        }

        [Fact]
        public async Task CreateResource_WithAdminScope()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.admin");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "superdupertjenestene",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Active",
                Homepage = "www.altinn.no",
                IsPartOf = "Altinn",
                Keywords = new List<Keyword>(),
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.GenericAccessResource,
                ResourceReferences = new List<ResourceReference>
                {
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "altinn:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "digdir:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "difi:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "krr:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "test:TestScope"
                    },
                }

            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        [Fact]
        public async Task CreateResource_WithValidPrefix()
        {
            var client = CreateClient();
            string[] prefixes = { "altinn", "digdir", "difi", "krr", "test", "digdirintern", "idporten", "digitalpostinnbygger", "minid", "move", "difitest" };
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write", prefixes);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "superdupertjenestene",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Active",
                Homepage = "www.altinn.no",
                IsPartOf = "Altinn",
                Keywords = new List<Keyword>(),
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.GenericAccessResource,
                ResourceReferences = new List<ResourceReference>
                {
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "altinn:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "digdir:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "difi:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "krr:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "test:TestScope"
                    },
                }

            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        [Fact]
        public async Task CreateResource_With_APPrefixWithoutRequiredResourceReference()
        {
            var client = CreateClient();
            string[] prefixes = { "altinn", "digdir", "difi", "krr", "test", "digdirintern", "idporten", "digitalpostinnbygger", "minid", "move", "difitest" };
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write", prefixes);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "app_superdupertjenestene",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Active",
                Homepage = "www.altinn.no",
                IsPartOf = "Altinn",
                Keywords = new List<Keyword>(),
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task CreateResource_With_APPrefixWithRequiredResourceReference()
        {
            var client = CreateClient();
            string[] prefixes = { "altinn", "digdir", "difi", "krr", "test", "digdirintern", "idporten", "digitalpostinnbygger", "minid", "move", "difitest" };
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write", prefixes);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "app_skd_superdupertjenestene",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Active",
                Homepage = "www.altinn.no",
                IsPartOf = "Altinn",
                Keywords = new List<Keyword>(),
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.AltinnApp,
                ResourceReferences = new List<ResourceReference>
                {
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn3,
                        ReferenceType = ReferenceType.ApplicationId,
                        Reference = "skd/superdupertjenestene"
                    },

                }

            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        [Fact]
        public async Task CreateMaskinportenSchemaResource_WithoutScope_BadRequest()
        {
            var client = CreateClient();
            string[] prefixes = { "altinn", "digdir", "difi", "krr", "test", "digdirintern", "idporten", "digitalpostinnbygger", "minid", "move", "difitest" };
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write", prefixes);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "schema_test",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Active",
                Homepage = "www.altinn.no",
                IsPartOf = "Altinn",
                Keywords = new List<Keyword>(),
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.MaskinportenSchema
            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            string content = await response.Content.ReadAsStringAsync(CancellationToken);
            Assert.Contains("Missing maskinporten scopen for MaskinportenSchema resource", content);
        }


        [Fact]
        public async Task CreateMaskinportenSchemaResource_WitScope_Ceated()
        {
            var client = CreateClient();
            string[] prefixes = { "altinn", "digdir", "difi", "krr", "test", "digdirintern", "idporten", "digitalpostinnbygger", "minid", "move", "difitest" };
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write", prefixes);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "schema_test",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Active",
                Homepage = "www.altinn.no",
                IsPartOf = "Altinn",
                Keywords = new List<Keyword>(),
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.MaskinportenSchema,
                ResourceReferences = new List<ResourceReference>
                {
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "altinn:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "digdir:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "difi:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "krr:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "test:TestScope"
                    },
                }
            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        [Fact]
        public async Task CreateResource_WithInvalidPrefix()
        {
            var client = CreateClient();
            string[] prefixes = { "altinn", "digdir" };
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write", prefixes);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "superdupertjenestene",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Active",
                Homepage = "www.altinn.no",
                IsPartOf = "Altinn",
                Keywords = new List<Keyword>(),
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.GenericAccessResource,
                ResourceReferences = new List<ResourceReference>
                {
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "altinn:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "digdir:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "difi:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "krr:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "test:TestScope"
                    },
                }

            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);

            ValidationProblemDetails? errordetails = JsonSerializer.Deserialize<ValidationProblemDetails>(responseContent, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.NotNull(errordetails);

            Assert.Single(errordetails.Errors);
            Assert.Equal(3, errordetails.Errors["InvalidPrefix"].Length);
        }

        [Fact]
        public async Task UpdateResource_WithAdminScope()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.admin");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "altinn_access_management",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Active",
                Homepage = "www.altinn.no",
                IsPartOf = "Altinn",
                Keywords = new List<Keyword>(),
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.GenericAccessResource,
                ResourceReferences = new List<ResourceReference>
                {
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "altinn:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "digdir:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "difi:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "krr:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "test:TestScope"
                    },
                }

            };

            string requestUri = $"resourceregistry/api/v1/Resource/{resource.Identifier}";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Put, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task UpdateResource_WithValidPrefix()
        {
            var client = CreateClient();
            string[] prefixes = { "altinn", "digdir", "difi", "krr", "test", "digdirintern", "idporten", "digitalpostinnbygger", "minid", "move", "difitest" };
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write", prefixes);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "altinn_access_management",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Active",
                Homepage = "www.altinn.no",
                IsPartOf = "Altinn",
                Keywords = new List<Keyword>(),
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.GenericAccessResource,
                ResourceReferences = new List<ResourceReference>
                {
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "altinn:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "digdir:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "difi:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "krr:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "test:TestScope"
                    },
                }

            };

            string requestUri = $"resourceregistry/api/v1/Resource/{resource.Identifier}";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Put, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task UpdateResource_WithInvalidPrefix()
        {
            var client = CreateClient();
            string[] prefixes = { "altinn", "digdir" };
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write", prefixes);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "altinn_access_management",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Active",
                Homepage = "www.altinn.no",
                IsPartOf = "Altinn",
                Keywords = new List<Keyword>(),
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.GenericAccessResource,
                ResourceReferences = new List<ResourceReference>
                {
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "altinn:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "digdir:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "difi:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "krr:TestScope"
                    },
                    new()
                    {
                        ReferenceSource = ReferenceSource.Altinn2,
                        ReferenceType = ReferenceType.MaskinportenScope,
                        Reference = "test:TestScope"
                    },
                }

            };

            string requestUri = $"resourceregistry/api/v1/Resource/{resource.Identifier}";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Put, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);

            ValidationProblemDetails? errordetails = JsonSerializer.Deserialize<ValidationProblemDetails>(responseContent, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.NotNull(errordetails);

            Assert.Single(errordetails.Errors);
            Assert.Equal(3, errordetails.Errors["InvalidPrefix"].Length);
        }

        [Fact]
        public async Task SetResourcePolicy_OK()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("digdir", "991825827", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "altinn_access_management"
            };
            string fileName = $"{resource.Identifier}.xml";
            string filePath = $"Data/ResourcePolicies/{fileName}";

            Uri requestUri = new Uri($"resourceregistry/api/v1/Resource/{resource.Identifier}/policy", UriKind.Relative);

            ByteArrayContent fileContent = new ByteArrayContent(File.ReadAllBytes(filePath));
            fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");

            MultipartFormDataContent content = new();
            content.Add(fileContent, "policyFile", fileName);

            HttpRequestMessage httpRequestMessage = new() { Method = HttpMethod.Post, RequestUri = requestUri, Content = content };
            httpRequestMessage.Headers.Add("ContentType", "multipart/form-data");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        [Fact]
        public async Task SetResourcePolicy_Invalid_UnknownResource()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource() { Identifier = "altinn_access_management" };
            string fileName = $"{resource.Identifier}.xml";
            string filePath = $"Data/ResourcePolicies/{fileName}";

            // unknown_resource as id in uri
            Uri requestUri = new Uri($"resourceregistry/api/v1/Resource/unknown_resource/policy", UriKind.Relative);

            ByteArrayContent fileContent = new ByteArrayContent(File.ReadAllBytes(filePath));
            fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");

            MultipartFormDataContent content = new();
            content.Add(fileContent, "policyFile", fileName);

            HttpRequestMessage httpRequestMessage = new() { Method = HttpMethod.Post, RequestUri = requestUri, Content = content };
            httpRequestMessage.Headers.Add("ContentType", "multipart/form-data");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("Unknown resource", responseContent.Replace('"', ' ').Trim());
        }

        [Fact]
        public async Task GetResourcePolicy_OK()
        {
            var client = CreateClient();
            ServiceResource resource = new ServiceResource() { Identifier = "altinn_access_management" };
            string fileName = $"{resource.Identifier}.xml";
            string filePath = $"Data/ResourcePolicies/{fileName}";

            Uri requestUri = new Uri($"resourceregistry/api/v1/Resource/{resource.Identifier}/policy", UriKind.Relative);

            HttpRequestMessage httpRequestMessage = new() { Method = HttpMethod.Get, RequestUri = requestUri };
            httpRequestMessage.Headers.Add("ContentType", "multipart/form-data");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task UpdateResourcePolicy_OK()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("digdir", "991825827", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource() { Identifier = "altinn_access_management" };
            string fileName = $"{resource.Identifier}.xml";
            string filePath = $"Data/ResourcePolicies/{fileName}";

            Uri requestUri = new Uri($"resourceregistry/api/v1/Resource/{resource.Identifier}/policy", UriKind.Relative);

            ByteArrayContent fileContent = new ByteArrayContent(File.ReadAllBytes(filePath));
            fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");

            MultipartFormDataContent content = new();
            content.Add(fileContent, "policyFile", fileName);

            HttpRequestMessage httpRequestMessage = new() { Method = HttpMethod.Put, RequestUri = requestUri, Content = content };
            httpRequestMessage.Headers.Add("ContentType", "multipart/form-data");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        [Fact]
        public async Task UpdateResourcePolicy_InvalidResourceId()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("digdir", "991825827", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            ServiceResource resource = new ServiceResource() { Identifier = "altinn_access_management" };
            string fileName = $"{resource.Identifier}_invalid_resourceid.xml";
            string filePath = $"Data/ResourcePolicies/{fileName}";

            Uri requestUri = new Uri($"resourceregistry/api/v1/Resource/{resource.Identifier}/policy", UriKind.Relative);

            ByteArrayContent fileContent = new ByteArrayContent(File.ReadAllBytes(filePath));
            fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");

            MultipartFormDataContent content = new();
            content.Add(fileContent, "policyFile", fileName);

            HttpRequestMessage httpRequestMessage = new() { Method = HttpMethod.Put, RequestUri = requestUri, Content = content };
            httpRequestMessage.Headers.Add("ContentType", "multipart/form-data");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("\"Policy not accepted: Contains rules for a different registry resource\"", responseContent);
        }

        [Fact]
        public async Task UpdateResourcePolicy_MissingResourceId()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("digdir", "991825827", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            ServiceResource resource = new ServiceResource() { Identifier = "altinn_access_management" };
            string fileName = $"{resource.Identifier}_invalid_missing_resourceid.xml";
            string filePath = $"Data/ResourcePolicies/{fileName}";

            Uri requestUri = new Uri($"resourceregistry/api/v1/Resource/{resource.Identifier}/policy", UriKind.Relative);

            ByteArrayContent fileContent = new ByteArrayContent(File.ReadAllBytes(filePath));
            fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");

            MultipartFormDataContent content = new();
            content.Add(fileContent, "policyFile", fileName);

            HttpRequestMessage httpRequestMessage = new() { Method = HttpMethod.Put, RequestUri = requestUri, Content = content };
            httpRequestMessage.Headers.Add("ContentType", "multipart/form-data");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("Policy not accepted: Contains rule without reference to registry resource id", responseContent.Replace('"', ' ').Trim());
        }

        [Fact]
        public async Task UpdateResource_Ok()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            ServiceResource resource = new ServiceResource()
            {
                Identifier = "altinn_access_management",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Completed",
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.GenericAccessResource
            };

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            string requestUri = "resourceregistry/api/v1/Resource/altinn_access_management";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Put, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task UpdateResource_WithInvalidIdentifier_Ok()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            ServiceResource resource = new ServiceResource()
            {
                Identifier = "skd-with_invalid.identifier",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Completed",
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.GenericAccessResource
            };

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            string requestUri = "resourceregistry/api/v1/Resource/skd-with_invalid.identifier";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Put, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task UpdateResource_MissingTitleNynorsk()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            ServiceResource resource = new ServiceResource()
            {
                Identifier = "altinn_access_management",
                Title = new Dictionary<string, string> { { "en", " " }, { "nb", "" } },
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Completed",
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                }
            };

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            string requestUri = "resourceregistry/api/v1/Resource/altinn_access_management";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Put, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            string content = await response.Content.ReadAsStringAsync(CancellationToken);
            Assert.Contains("Missing title in nynorsk", content);
            Assert.Contains("Missing title in english", content);
            Assert.Contains("Missing title in bokmal", content);
        }

        [Fact]
        public async Task UpdateResource_MissingDescriptionBokmal()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            ServiceResource resource = new ServiceResource()
            {
                Identifier = "altinn_access_management",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Description = new Dictionary<string, string> { { "en", "English" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Completed",
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                }
            };

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            string requestUri = "resourceregistry/api/v1/Resource/altinn_access_management";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Put, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            string content = await response.Content.ReadAsStringAsync(CancellationToken);
            Assert.Contains("Missing Description in bokmal nb", content);
        }


        [Fact]
        public async Task UpdateResource_EmptyDescriptionBokmal()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            ServiceResource resource = new ServiceResource()
            {
                Identifier = "altinn_access_management",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Description = new Dictionary<string, string> { { "en", "" }, { "nb", " " } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Completed",
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                }
            };

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            string requestUri = "resourceregistry/api/v1/Resource/altinn_access_management";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Put, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            string content = await response.Content.ReadAsStringAsync(CancellationToken);
            Assert.Contains("Missing Description in bokmal nb", content);
            Assert.Contains("Missing Description in english en", content);
            Assert.Contains("Missing Description in nynorsk nn", content);
        }

        [Fact]
        public async Task UpdateResource_MissingRightsDecriptionEngelsk()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            ServiceResource resource = new ServiceResource()
            {
                Identifier = "altinn_access_management",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "nb", "" }, { "nn", " " } },
                Status = "Completed",
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                }
            };

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            string requestUri = "resourceregistry/api/v1/Resource/altinn_access_management";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Put, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            string content = await response.Content.ReadAsStringAsync(CancellationToken);
            Assert.Contains("Missing RightDescription in english en", content);
            Assert.Contains("Missing RightDescription in nynorsk nn", content);
            Assert.Contains("Missing RightDescription in bokmal nb", content);
        }

        [Fact]
        public async Task UpdateResource_MissingRightsDecriptionEngelskButNotDelegatable()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            ServiceResource resource = new ServiceResource()
            {
                Identifier = "altinn_access_management",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Completed",
                Delegable = false,
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.GenericAccessResource
            };

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            string requestUri = "resourceregistry/api/v1/Resource/altinn_access_management";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Put, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }


        [Fact]
        public async Task UpdateResource_BadRequest()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("digdir", "991825827", "altinn:resourceregistry/resource.write");
            ServiceResource resource = new ServiceResource() { Identifier = "wrong_non_matcing_id" };

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            string requestUri = "resourceregistry/api/v1/Resource/altinn_access_management";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Put, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task CreateResource_Ok()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource()
            {
                Identifier = "superdupertjenestene",
                Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
                Status = "Completed",
                ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                },
                ResourceType = ResourceType.GenericAccessResource,
            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        [Fact]
        public async Task CreateResource_UnAuthorized()
        {
            var client = CreateClient();
            ServiceResource resource = new ServiceResource()
            {
                Identifier = "superdupertjenestene",
                Title = new Dictionary<string, string>() { { "en", "Super Duper Tjenestene" } },
                Description = new Dictionary<string, string>() { { "nb", "Dette er en super duper tjeneste" } },
                RightDescription = new Dictionary<string, string> { { "nb", "Dette gir mottakere rett til super duper tjeenste" } },
                Status = "Completed",
                HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
                {
                    Organization = "974761076",
                    Orgcode = "skd",
                }
            };

            string requestUri = "resourceregistry/api/v1/Resource/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task UpdateResourcePolicy_OK_AdminScope_NotResourceOwner()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("digdir", "991825827", "altinn:resourceregistry/resource.admin");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource() { Identifier = "altinn_access_management_skd" };
            string fileName = $"{resource.Identifier}.xml";
            string filePath = $"Data/ResourcePolicies/{fileName}";

            Uri requestUri = new Uri($"resourceregistry/api/v1/Resource/{resource.Identifier}/policy", UriKind.Relative);

            ByteArrayContent fileContent = new ByteArrayContent(File.ReadAllBytes(filePath));
            fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");

            MultipartFormDataContent content = new();
            content.Add(fileContent, "policyFile", fileName);

            HttpRequestMessage httpRequestMessage = new() { Method = HttpMethod.Put, RequestUri = requestUri, Content = content };
            httpRequestMessage.Headers.Add("ContentType", "multipart/form-data");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        [Fact]
        public async Task UpdateResourcePolicy_Forbidden_NotResourceOwner()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("ttd", "991825888", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            ServiceResource resource = new ServiceResource() { Identifier = "altinn_access_management_skd" };
            string fileName = $"{resource.Identifier}.xml";
            string filePath = $"Data/ResourcePolicies/{fileName}";

            Uri requestUri = new Uri($"resourceregistry/api/v1/Resource/{resource.Identifier}/policy", UriKind.Relative);

            ByteArrayContent fileContent = new ByteArrayContent(File.ReadAllBytes(filePath));
            fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");

            MultipartFormDataContent content = new();
            content.Add(fileContent, "policyFile", fileName);

            HttpRequestMessage httpRequestMessage = new() { Method = HttpMethod.Put, RequestUri = requestUri, Content = content };
            httpRequestMessage.Headers.Add("ContentType", "multipart/form-data");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task UpdateResourcePolicy_UnAuthorized()
        {
            var client = CreateClient();
            ServiceResource resource = new ServiceResource() { Identifier = "altinn_access_management" };
            string fileName = $"{resource.Identifier}.xml";
            string filePath = $"Data/ResourcePolicies/{fileName}";

            Uri requestUri = new Uri($"resourceregistry/api/v1/Resource/{resource.Identifier}/policy", UriKind.Relative);

            ByteArrayContent fileContent = new ByteArrayContent(File.ReadAllBytes(filePath));
            fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");

            MultipartFormDataContent content = new();
            content.Add(fileContent, "policyFile", fileName);

            HttpRequestMessage httpRequestMessage = new() { Method = HttpMethod.Put, RequestUri = requestUri, Content = content };
            httpRequestMessage.Headers.Add("ContentType", "multipart/form-data");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        /// <summary>
        /// Deletes a resource that user is authorized for
        /// Expected result: Return httpStatus No content statuscode
        /// </summary>
        [Fact]
        public async Task Delete_AuthorizedUser_ValidResource_NoPolicyFile_ReturnsNoContent()
        {
            var client = CreateClient();
            // Arrange            
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string resourceId = "altinn_access_management_skd";
            string requestUri = $"resourceregistry/api/v1/Resource/{resourceId}";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Delete, requestUri);

            // Act
            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        /// <summary>
        /// Deletes a resource that user is authorized for
        /// Expected result: Return httpStatus nocontent statuscode
        /// </summary>
        [Fact]
        public async Task Delete_AdminScope_ValidResource_WithPolicy_ReturnsNoContent()
        {
            // Arrange
            var client = CreateClient();

            string token = PrincipalUtil.GetOrgToken("digdir", "991825827", "altinn:resourceregistry/resource.admin");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string resourceId = "altinn_access_management_skd_delme";
            string requestUri = $"resourceregistry/api/v1/Resource/{resourceId}";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Delete, requestUri);

            // Act
            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        /// <summary>
        /// Deletes a resource that user is authorized for
        /// Expected result: Return httpStatus unauthorized statuscode
        /// </summary>
        [Fact]
        public async Task Delete_UnAuthorized_ValidResource_ReturnsUnauthorized()
        {
            var client = CreateClient();
            // Arrange
            string resourceId = "altinn_access_management_skd";
            string requestUri = $"resourceregistry/api/v1/Resource/{resourceId}";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Delete, requestUri);

            // Act
            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        /// <summary>
        /// Deletes a resource that user is authorized for
        /// Expected result: Return httpStatus forbidden statuscode
        /// </summary>
        [Fact]
        public async Task Delete_Forbidden_ValidResource_ReturnsForbidden()
        {
            var client = CreateClient();
            // Arrange            
            string token = PrincipalUtil.GetOrgToken("digdir", "991825827", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string resourceId = "altinn_access_management_skd";
            string requestUri = $"resourceregistry/api/v1/Resource/{resourceId}";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Delete, requestUri);

            // Act
            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        /// <summary>
        /// Attempts to delete a resource that does not exist
        /// Expected result: Return httpStatus not found statuscode
        /// </summary>
        [Fact]
        public async Task Delete_DoesentExist_ReturnsNotFound()
        {
            var client = CreateClient();
            // Arrange            
            string token = PrincipalUtil.GetOrgToken("digdir", "991825827", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string resourceId = "fail-you-can-never-find-me";
            string requestUri = $"resourceregistry/api/v1/Resource/{resourceId}";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Delete, requestUri);

            // Act
            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        /// <summary>
        /// Attempts to delete a resource that does not exist
        /// Expected result: Return httpStatus not found statuscode
        /// </summary>
        [Fact]
        public async Task Delete_PolicyDoesentExist_ReturnsOK()
        {
            var client = CreateClient();
            // Arrange            
            string token = PrincipalUtil.GetOrgToken("digdir", "991825827", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string resourceId = "fail-you-can-never-find-me";
            string requestUri = $"resourceregistry/api/v1/Resource/{resourceId}";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Delete, requestUri);

            // Act
            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task Export_OK()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/Resource/export";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
            {
            };

            httpRequestMessage.Headers.Add("Accept", "application/text");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

            Assert.True(response.IsSuccessStatusCode);
            string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
            Assert.NotNull(responseContent);

            // Exports every resource in Data/Resources. Error text would also come back with status 200, so parse it
            RdfTestHelper.ParseTurtle(responseContent);
        }

        [Fact]
        public async Task GetSubjectsForResource()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            string requestUri = "resourceregistry/api/v1/resource/skd_mva/policy/subjects";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
            {
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);
            Paginated<AttributeMatchV2>? subjectResources = await response.Content.ReadFromJsonAsync<Paginated<AttributeMatchV2>>(cancellationToken: CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task GetResourceForSubjects()
        {
            var client = CreateClient();
            string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            List<string> subjects = new List<string>();
            subjects.Add("urn:altinn:rolecode:utinn");

            string requestUri = "resourceregistry/api/v1/resource/bysubjects/";

            HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(subjects), Encoding.UTF8, "application/json")
            };

            httpRequestMessage.Headers.Add("Accept", "application/json");
            httpRequestMessage.Headers.Add("ContentType", "application/json");

            HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);
            Paginated<SubjectResources>? subjectResources = await response.Content.ReadFromJsonAsync<Paginated<SubjectResources>>(cancellationToken: CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull(subjectResources);
            Assert.NotNull(subjectResources.Items.FirstOrDefault(r => r.Subject.Urn.Contains("utinn")));
        }

        [Fact]
        public async Task GetUpdatedResourceSubjects_WithoutParameters()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/resource/updated/";

            HttpResponseMessage response = await client.GetAsync(requestUri, CancellationToken);
            Paginated<UpdatedResourceSubject>? subjectResources = await response.Content.ReadFromJsonAsync<Paginated<UpdatedResourceSubject>>(cancellationToken: CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull(subjectResources);
            Assert.NotNull(subjectResources.Items.FirstOrDefault(r => r.ResourceUrn.ToString().Contains("first")));
        }

        [Fact]
        public async Task GetUpdatedResourceSubjects_HasNextLink()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/resource/updated/?limit=2";

            HttpResponseMessage response = await client.GetAsync(requestUri, CancellationToken);
            Paginated<UpdatedResourceSubject>? subjectResources = await response.Content.ReadFromJsonAsync<Paginated<UpdatedResourceSubject>>(cancellationToken: CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull(subjectResources);
            Assert.NotNull(subjectResources.Items.FirstOrDefault(r => r.ResourceUrn.ToString().Contains("altinn")));
            Assert.NotNull(subjectResources.Links.Next);
            var token = Opaque.Create(new UpdatedResourceSubjectsContinuationToken(subjectResources.Items.Last().ResourceUrn, subjectResources.Items.Last().SubjectUrn));
            Assert.Contains($"?since=2024-02-01T00%3A00%3A00.0000000%2B00%3A00&token={token}&limit=2", subjectResources.Links.Next);
        }

        [Fact]
        public async Task GetUpdatedResourceSubjects_WithSkipPast()
        {
            var client = CreateClient();
            var token = Opaque.Create(new UpdatedResourceSubjectsContinuationToken(new Uri("urn:altinn:resource:second"), new Uri("urn:altinn:rolecode:foobar")));
            string requestUri = $"resourceregistry/api/v1/resource/updated/?Since=2024-02-01T00:00:00.0000000%2B00:00&token={token}&limit=2";

            HttpResponseMessage response = await client.GetAsync(requestUri, CancellationToken);
            Paginated<UpdatedResourceSubject>? subjectResources = await response.Content.ReadFromJsonAsync<Paginated<UpdatedResourceSubject>>(cancellationToken: CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull(subjectResources);
        }

        [Fact]
        public async Task GetUpdatedResourceSubjects_WithInvalidLimit()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/resource/updated/?limit=100000";

            HttpResponseMessage response = await client.GetAsync(requestUri, CancellationToken);
            ValidationProblemDetails? errordetails = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(cancellationToken: CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.NotNull(errordetails);
        }

        [Fact]
        public async Task GetUpdatedResourceSubjects_WithInvalidDateTime()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/resource/updated/?since=xxx";

            HttpResponseMessage response = await client.GetAsync(requestUri, CancellationToken);
            ValidationProblemDetails? errordetails = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(cancellationToken: CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.NotNull(errordetails);

            Assert.Single(errordetails.Errors);
            Assert.NotNull(errordetails.Errors["since"]);
        }

        [Fact]
        public async Task GetUpdatedResourceSubjects_WithInvalidSkipPast()
        {
            var client = CreateClient();
            string requestUri = "resourceregistry/api/v1/resource/updated/?token=xxx";

            HttpResponseMessage response = await client.GetAsync(requestUri, CancellationToken);
            ValidationProblemDetails? errordetails = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(cancellationToken: CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.NotNull(errordetails);
        }
    }
}
