using Altinn.Platform.Storage.Interface.Models;
using Altinn.ResourceRegistry.Controllers;
using Altinn.ResourceRegistry.Core;
using Altinn.ResourceRegistry.Core.AccessLists;
using Altinn.ResourceRegistry.Core.Constants;
using Altinn.ResourceRegistry.Core.Enums;
using Altinn.ResourceRegistry.Core.Exceptions;
using Altinn.ResourceRegistry.Core.Models;
using Altinn.ResourceRegistry.Core.ServiceOwners;
using Altinn.ResourceRegistry.Core.Services;
using Altinn.ResourceRegistry.Core.Services.Interfaces;
using Altinn.ResourceRegistry.Models;
using Altinn.ResourceRegistry.Tests.Mocks;
using Altinn.ResourceRegistry.Tests.Utils;
using Altinn.ResourceRegistry.TestUtils;
using AngleSharp.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Npgsql;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using VDS.RDF;

namespace Altinn.ResourceRegistry.Tests;

public class ResourceControllerWithDbTests(DbFixture dbFixture, WebApplicationFixture webApplicationFixture)
        : WebApplicationTests(dbFixture, webApplicationFixture)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    private const string ORG_NR = "974761076";

    private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    protected IResourceRegistryRepository Repository => Services.GetRequiredService<IResourceRegistryRepository>();
    protected AdvanceableTimeProvider TimeProvider => Services.GetRequiredService<AdvanceableTimeProvider>();


    private HttpClient CreateAuthenticatedClient()
    {
        var client = CreateClient();

        var token = PrincipalUtil.GetOrgToken("skd", "974761076", AuthzConstants.SCOPE_ACCESS_LIST_WRITE);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return client;
    }

    /// <summary>
    /// Scenario: Two different resources is registrated on two different roles.
    /// </summary>
    /// <returns></returns>
    [Fact]
    public async Task GetResourceForSubjects()
    {
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:skd_mva", ["urn:altinn:rolecode:utinn"], "skd"), cancellationToken: CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:skd_flyttemelding", ["urn:altinn:rolecode:utinn", "urn:altinn:rolecode:dagl"], "skd"), cancellationToken: CancellationToken);

        using var client = CreateAuthenticatedClient();

        List<string> subjects = new List<string>();
        subjects.Add("urn:altinn:rolecode:utinn");
        subjects.Add("urn:altinn:rolecode:dagl");

        string requestUri = "resourceregistry/api/v1/resource/bysubjects/";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
        {
            Content = new StringContent(JsonSerializer.Serialize(subjects), Encoding.UTF8, "application/json")
        };

        httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Paginated<SubjectResources>? subjectResourcesPaginated = await response.Content.ReadFromJsonAsync<Paginated<SubjectResources>>(cancellationToken: CancellationToken);
        Assert.NotNull(subjectResourcesPaginated);
        List<SubjectResources> subjectResources = subjectResourcesPaginated.Items.ToList();

        Assert.Equal(2, subjectResources.Count);
        Assert.Equal(2, subjectResources[0].Resources.Count);
        Assert.Single(subjectResources[1].Resources);
        Assert.NotNull(subjectResources.FirstOrDefault(r => r.Subject.Urn.Contains("utinn")));
    }

    /// <summary>
    /// Scenario: Two different resources is registrated on two different roles.
    /// </summary>
    /// <returns></returns>
    [Fact]
    public async Task GetSubjectsForPolicy()
    {
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:skd_mva", ["urn:altinn:rolecode:utinn"], "skd"), cancellationToken: CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:skd_flyttemelding", ["urn:altinn:rolecode:utinn", "urn:altinn:rolecode:dagl"], "skd"), cancellationToken: CancellationToken);

        using var client = CreateAuthenticatedClient();

        string requestUri = "resourceregistry/api/v1/resource/skd_mva/policy/subjects";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
        {
        };

        httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);
        Paginated<AttributeMatchV2>? subjectMatch = await response.Content.ReadFromJsonAsync<Paginated<AttributeMatchV2>>(cancellationToken: CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(subjectMatch);
    }

    [Fact]
    public async Task SetResourcePolicy_OK()
    {
        // Add one that should be marked as deleted when updating with policy
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:altinn_access_management", ["urn:altinn:rolecode:tobedeleted"], "skd"), cancellationToken: CancellationToken);

        ServiceResource resource = new ServiceResource()
        {
            Identifier = "altinn_access_management",
            HasCompetentAuthority = new CompetentAuthority()
            {
                Organization = "974761076",
                Orgcode = "skd"
            }
        };
        await Repository.CreateResource(resource, CancellationToken);

        using var client = CreateClient();
        string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);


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

        requestUri = new Uri("resourceregistry/api/v1/resource/altinn_access_management/policy/subjects", UriKind.Relative);

        httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
        {
        };

        httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response2 = await client.SendAsync(httpRequestMessage, CancellationToken);
        Paginated<AttributeMatchV2>? subjectMatch = await response2.Content.ReadFromJsonAsync<Paginated<AttributeMatchV2>>(cancellationToken: CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response2.StatusCode);
        Assert.NotNull(subjectMatch);

        // ensure we don't get the deleted subject
        Assert.Single(subjectMatch.Items);
        Assert.Equal("admai", subjectMatch.Items.First().Value);

    }

    [Fact]
    public async Task GetUpdatedResourceSubjects_Paginates()
    {
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:foo", ["urn:altinn:rolecode:r001", "urn:altinn:rolecode:r002"], "ttd"), cancellationToken: CancellationToken);

        using var client = CreateClient();
        string requestUri = "resourceregistry/api/v1/resource/updated/?limit=1";

        HttpResponseMessage response = await client.GetAsync(requestUri, CancellationToken);
        Paginated<UpdatedResourceSubject>? subjectResources = await response.Content.ReadFromJsonAsync<Paginated<UpdatedResourceSubject>>(cancellationToken: CancellationToken);

        Assert.NotNull(subjectResources);
        Assert.Single(subjectResources.Items);
        Assert.NotNull(subjectResources.Links.Next);
        Assert.Contains("?since=20", subjectResources.Links.Next);
        var token = Opaque.Create(new UpdatedResourceSubjectsContinuationToken(subjectResources.Items.Last().ResourceUrn, subjectResources.Items.Last().SubjectUrn));
        Assert.Contains($"&token={token}&limit=1", subjectResources.Links.Next);

        Assert.True(Uri.TryCreate(subjectResources.Links.Next, UriKind.Absolute, out Uri? nextUri));
        Assert.NotNull(nextUri);
        response = await client.GetAsync(nextUri.PathAndQuery, CancellationToken);
        subjectResources = await response.Content.ReadFromJsonAsync<Paginated<UpdatedResourceSubject>>(cancellationToken: CancellationToken);

        Assert.NotNull(subjectResources);
        Assert.Single(subjectResources.Items);
        Assert.Equal("urn:altinn:rolecode:r002", subjectResources.Items.First().SubjectUrn.ToString());
        Assert.Null(subjectResources.Links.Next);
    }

    [Fact]
    public async Task GetResourceChanges_Paginates()
    {
        await Repository.CreateResource(CreateTestResource("changes_res1"), CancellationToken);
        await Repository.CreateResource(CreateTestResource("changes_res2"), CancellationToken);
        await Repository.CreateResource(CreateTestResource("changes_res3"), CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:changes_res1", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:changes_res2", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:changes_res3", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);

        using var client = CreateClient();

        HttpResponseMessage response = await client.GetAsync("resourceregistry/api/v1/resource/changes?limit=2", CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Paginated<ResourceChange>? changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);

        Assert.NotNull(changes);
        Assert.Equal(2, changes.Items.Count());
        Assert.Equal("changes_res1", changes.Items.First().ResourceId);
        Assert.Equal("changes_res2", changes.Items.Last().ResourceId);
        Assert.True(changes.Items.All(c => c.ChangedAt > DateTimeOffset.MinValue));
        Assert.NotNull(changes.Links.Next);
        Assert.Contains("?token=", changes.Links.Next);
        Assert.Contains("&limit=2", changes.Links.Next);

        Assert.True(Uri.TryCreate(changes.Links.Next, UriKind.Absolute, out Uri? nextUri));
        Assert.NotNull(nextUri);
        response = await client.GetAsync(nextUri.PathAndQuery, CancellationToken);
        changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);

        Assert.NotNull(changes);
        Assert.Single(changes.Items);
        Assert.Equal("changes_res3", changes.Items.First().ResourceId);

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
    public async Task GetResourceChanges_ResumesFromLastPageAfterNewChange()
    {
        ServiceResource resource1 = CreateTestResource("changes_resume_res1");
        await Repository.CreateResource(resource1, CancellationToken);
        await Repository.CreateResource(CreateTestResource("changes_resume_res2"), CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:changes_resume_res1", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:changes_resume_res2", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);

        using var client = CreateClient();

        // Drain the feed in one page, which is also the last page
        HttpResponseMessage response = await client.GetAsync("resourceregistry/api/v1/resource/changes", CancellationToken);
        Paginated<ResourceChange>? changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);
        Assert.NotNull(changes);
        Assert.Equal(2, changes.Items.Count());
        Assert.True(Uri.TryCreate(changes.Links.Next, UriKind.Absolute, out Uri? savedNextUri));
        Assert.NotNull(savedNextUri);

        // Check that the next page before update returns no next link, and empty content
        response = await client.GetAsync(savedNextUri.PathAndQuery, CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);

        Assert.NotNull(changes);
        Assert.Empty(changes.Items);
        Assert.Null(changes.Links.Next);

        // A change made after the consumer caught up is the only item when resuming from the saved link
        await Repository.UpdateResource(resource1, CancellationToken);

        response = await client.GetAsync(savedNextUri.PathAndQuery, CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);

        Assert.NotNull(changes);
        Assert.Single(changes.Items);
        Assert.Equal("changes_resume_res1", changes.Items.First().ResourceId);
        Assert.NotNull(changes.Links.Next);
    }

    [Fact]
    public async Task GetResourceChanges_ExcludesResourcesWithoutPolicy()
    {
        await Repository.CreateResource(CreateTestResource("changes_with_policy"), CancellationToken);
        await Repository.CreateResource(CreateTestResource("changes_without_policy"), CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:changes_with_policy", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);

        using var client = CreateClient();

        HttpResponseMessage response = await client.GetAsync("resourceregistry/api/v1/resource/changes", CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Paginated<ResourceChange>? changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);

        Assert.NotNull(changes);
        Assert.Single(changes.Items);
        Assert.Equal("changes_with_policy", changes.Items.First().ResourceId);
    }

    [Fact]
    public async Task GetResourceChanges_ListsResourceOnceAtItsLatestChange()
    {
        ServiceResource resource1 = CreateTestResource("changes_updated_res");
        await Repository.CreateResource(resource1, CancellationToken);
        await Repository.CreateResource(CreateTestResource("changes_other_res"), CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:changes_updated_res", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:changes_other_res", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);

        // Update the first resource - it should move to the end of the feed and still appear only once
        await Repository.UpdateResource(resource1, CancellationToken);

        using var client = CreateClient();

        HttpResponseMessage response = await client.GetAsync("resourceregistry/api/v1/resource/changes", CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Paginated<ResourceChange>? changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);

        Assert.NotNull(changes);
        Assert.Equal(2, changes.Items.Count());
        Assert.Equal("changes_other_res", changes.Items.First().ResourceId);
        Assert.Equal("changes_updated_res", changes.Items.Last().ResourceId);
    }

    [Fact]
    public async Task GetResourceChanges_PolicyUpdateBumpsChange()
    {
        // Resource without policy - should not be in the feed
        ServiceResource resource = new ServiceResource()
        {
            Identifier = "altinn_access_management",
            HasCompetentAuthority = new CompetentAuthority()
            {
                Organization = "974761076",
                Orgcode = "skd"
            }
        };
        var original = await Repository.CreateResource(resource, CancellationToken);

        // Resource with policy - in the feed
        await Repository.CreateResource(CreateTestResource("changes_baseline_res"), CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:changes_baseline_res", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);

        using var client = CreateClient();

        HttpResponseMessage response = await client.GetAsync("resourceregistry/api/v1/resource/changes", CancellationToken);
        Paginated<ResourceChange>? changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);
        Assert.NotNull(changes);
        Assert.Single(changes.Items);
        Assert.Equal("changes_baseline_res", changes.Items.First().ResourceId);

        // Upload a policy for the resource
        string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        string fileName = $"{resource.Identifier}.xml";
        string filePath = $"Data/ResourcePolicies/{fileName}";
        ByteArrayContent fileContent = new ByteArrayContent(File.ReadAllBytes(filePath));
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");
        MultipartFormDataContent content = new();
        content.Add(fileContent, "policyFile", fileName);
        Uri requestUri = new Uri($"resourceregistry/api/v1/Resource/{resource.Identifier}/policy", UriKind.Relative);
        HttpRequestMessage httpRequestMessage = new() { Method = HttpMethod.Post, RequestUri = requestUri, Content = content };
        httpRequestMessage.Headers.Add("ContentType", "multipart/form-data");

        HttpResponseMessage policyResponse = await client.SendAsync(httpRequestMessage, CancellationToken);
        Assert.Equal(HttpStatusCode.Created, policyResponse.StatusCode);
        var afterPolicy = await Repository.GetResource(resource.Identifier!, null, CancellationToken);
        Assert.NotNull(afterPolicy);
        Assert.Equal(original.CreatedAt, afterPolicy.CreatedAt);
        Assert.Equal(original.UpdatedAt, afterPolicy.UpdatedAt);
        Assert.Equal(original.VersionId, afterPolicy.VersionId);

        // The policy update should have bumped the resource into the feed, after the baseline resource
        response = await client.GetAsync("resourceregistry/api/v1/resource/changes", CancellationToken);
        changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);
        Assert.NotNull(changes);
        Assert.Equal(2, changes.Items.Count());
        Assert.Equal("changes_baseline_res", changes.Items.First().ResourceId);
        Assert.Equal("altinn_access_management", changes.Items.Last().ResourceId);
    }

    [Fact]
    public async Task GetResourceChanges_EmptyPolicyResourceIsListed()
    {
        // A policy may be empty on purpose - the resource must still be listed in the feed
        await Repository.CreateResource(CreateTestResource("changes_empty_policy_res"), CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:changes_empty_policy_res", [], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);

        using var client = CreateClient();

        HttpResponseMessage response = await client.GetAsync("resourceregistry/api/v1/resource/changes", CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Paginated<ResourceChange>? changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);

        Assert.NotNull(changes);
        Assert.Single(changes.Items);
        Assert.Equal("changes_empty_policy_res", changes.Items.First().ResourceId);
    }

    [Fact]
    public async Task GetResourceChanges_DeletedResourceIsExcluded()
    {
        await Repository.CreateResource(CreateTestResource("changes_deleted_res"), CancellationToken);
        await Repository.CreateResource(CreateTestResource("changes_kept_res"), CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:changes_deleted_res", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:changes_kept_res", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);

        using var client = CreateClient();

        HttpResponseMessage response = await client.GetAsync("resourceregistry/api/v1/resource/changes", CancellationToken);
        Paginated<ResourceChange>? changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);
        Assert.NotNull(changes);
        Assert.Equal(2, changes.Items.Count());

        await Repository.DeleteResource("changes_deleted_res", CancellationToken);

        response = await client.GetAsync("resourceregistry/api/v1/resource/changes", CancellationToken);
        changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);
        Assert.NotNull(changes);
        Assert.Single(changes.Items);
        Assert.Equal("changes_kept_res", changes.Items.First().ResourceId);
    }

    [Fact]
    public async Task GetResourceChanges_RecreatedResourceIsListedAfterPolicyUpload()
    {
        await Repository.CreateResource(CreateTestResource("changes_recreated_res"), CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:changes_recreated_res", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);
        await Repository.DeleteResource("changes_recreated_res", CancellationToken);

        await Repository.CreateResource(CreateTestResource("changes_recreated_res"), CancellationToken);

        using var client = CreateClient();

        // The policy was deleted with the resource, so the recreated resource has none yet.
        HttpResponseMessage response = await client.GetAsync("resourceregistry/api/v1/resource/changes", CancellationToken);
        Paginated<ResourceChange>? changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);
        Assert.NotNull(changes);
        Assert.Empty(changes.Items);

        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:changes_recreated_res", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);

        response = await client.GetAsync("resourceregistry/api/v1/resource/changes", CancellationToken);
        changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);
        Assert.NotNull(changes);
        Assert.Single(changes.Items);
        Assert.Equal("changes_recreated_res", changes.Items.First().ResourceId);
    }

    [Fact]
    public async Task SetResourceSubjects_DeletedResource_KeepsDeletionTimeAndLeavesPolicyFlagUnset()
    {
        await Repository.CreateResource(CreateTestResource("changes_late_upload_res"), CancellationToken);
        Assert.NotNull(await Repository.DeleteResource("changes_late_upload_res", CancellationToken));
        DateTimeOffset? deletedAt = await DeletedAt("changes_late_upload_res");
        Assert.NotNull(deletedAt);

        // A policy upload that started before the deletion can finish after it.
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:changes_late_upload_res", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);

        Assert.Equal(deletedAt, await DeletedAt("changes_late_upload_res"));

        await Repository.CreateResource(CreateTestResource("changes_late_upload_res"), CancellationToken);

        using var client = CreateClient();

        HttpResponseMessage response = await client.GetAsync("resourceregistry/api/v1/resource/changes", CancellationToken);
        Paginated<ResourceChange>? changes = await response.Content.ReadFromJsonAsync<Paginated<ResourceChange>>(cancellationToken: CancellationToken);
        Assert.NotNull(changes);
        Assert.Empty(changes.Items);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1001)]
    public async Task GetResourceChanges_InvalidLimit_ReturnsValidationProblem(int limit)
    {
        using var client = CreateClient();

        HttpResponseMessage response = await client.GetAsync($"resourceregistry/api/v1/resource/changes?limit={limit}", CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SetResourceSubjects_OK()
    {
        using var client = CreateClient();
        string requestUri = "resourceregistry/api/v1/resource/updated/";
        HttpResponseMessage response;
        Paginated<UpdatedResourceSubject>? subjectResources;

        UpdatedResourceSubject Subject(string roleCode)
        {
            return subjectResources.Items.Single(x => x.SubjectUrn.ToString() == $"urn:altinn:rolecode:{roleCode}");
        }

        DateTimeOffset UpdatedAtFor(string roleCode)
        {
            return Subject(roleCode)!.UpdatedAt;
        }

        // 1: First add some resources
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:foo", ["urn:altinn:rolecode:r001", "urn:altinn:rolecode:r002", "urn:altinn:rolecode:r003"], "ttd"), cancellationToken: CancellationToken);

        response = await client.GetAsync(requestUri, CancellationToken);
        subjectResources = await response.Content.ReadFromJsonAsync<Paginated<UpdatedResourceSubject>>(cancellationToken: CancellationToken);

        // Check that all pairs are returned, each with a updatedAt timestamp and deleted = false
        Assert.NotNull(subjectResources);
        Assert.Equal(3, subjectResources.Items.Count());
        Assert.True(subjectResources.Items.All(x => x.UpdatedAt > DateTimeOffset.MinValue));
        Assert.True(subjectResources.Items.All(x => x.Deleted == false));
        var role001Timestamp = UpdatedAtFor("r001");
        var role002Timestamp = UpdatedAtFor("r002");
        var role003Timestamp = UpdatedAtFor("r003");

        // 2: Now update the resource to delete subject r002, and add subject r004
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:foo", ["urn:altinn:rolecode:r001", "urn:altinn:rolecode:r003", "urn:altinn:rolecode:r004"], "ttd"), cancellationToken: CancellationToken);

        response = await client.GetAsync(requestUri, CancellationToken);
        subjectResources = await response.Content.ReadFromJsonAsync<Paginated<UpdatedResourceSubject>>(cancellationToken: CancellationToken);

        // There should be four pairs, but the item with rolecode:r002 should be marked as deleted with a higher timestamp. r001 and r003 should have the same timestamp as before
        // r004 should have the same timestamp as r002
        Assert.NotNull(subjectResources);
        Assert.Equal(4, subjectResources.Items.Count());
        Assert.NotNull(subjectResources.Items.SingleOrDefault(x => x.SubjectUrn.ToString() == "urn:altinn:rolecode:r002" && x.Deleted));
        Assert.True(role001Timestamp == UpdatedAtFor("r001"));
        Assert.True(role002Timestamp < UpdatedAtFor("r002"));
        Assert.True(role003Timestamp == UpdatedAtFor("r003"));
        Assert.True(UpdatedAtFor("r002") == UpdatedAtFor("r004"));
        role002Timestamp = UpdatedAtFor("r002");

        // 3: Now update the resource to have no subjects
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:foo", [], "ttd"), cancellationToken: CancellationToken);

        response = await client.GetAsync(requestUri, CancellationToken);
        subjectResources = await response.Content.ReadFromJsonAsync<Paginated<UpdatedResourceSubject>>(cancellationToken: CancellationToken);

        // There should be four pairs, all marked as deleted. r001, r003 and r004 should have new, identical timestamps. r002, which was already deleted, should have the same timestamp as before
        Assert.NotNull(subjectResources);
        Assert.Equal(4, subjectResources.Items.Count());
        Assert.True(subjectResources.Items.All(x => x.Deleted));
        Assert.True(role001Timestamp < UpdatedAtFor("r001"));
        Assert.True(role002Timestamp == UpdatedAtFor("r002"));
        Assert.True(UpdatedAtFor("r001") == UpdatedAtFor("r003") && UpdatedAtFor("r003") == UpdatedAtFor("r004"));

        // 4. Reenable the resource with r001 and r003
        await Repository.SetResourceSubjects(CreateResourceSubjects("urn:altinn:resource:foo", ["urn:altinn:rolecode:r001", "urn:altinn:rolecode:r003"], "ttd"), cancellationToken: CancellationToken);

        response = await client.GetAsync(requestUri, CancellationToken);
        subjectResources = await response.Content.ReadFromJsonAsync<Paginated<UpdatedResourceSubject>>(cancellationToken: CancellationToken);

        // There should be four pairs, but r001 and r003 should no longer be marked as deleted. They should have new, identical timestamps
        Assert.NotNull(subjectResources);
        Assert.Equal(4, subjectResources.Items.Count());
        Assert.True(!Subject("r001").Deleted && !Subject("r003").Deleted);
        Assert.True(UpdatedAtFor("r001") == UpdatedAtFor("r003"));
        Assert.True(UpdatedAtFor("r001") > UpdatedAtFor("r004"));
    }

    /// <summary>
    /// Scenario: Reload subject resources for rrh-innlevering. App not imported to registry. Expects 12 subjects
    /// </summary>
    /// <returns></returns>
    [Fact]
    public async Task GetSubjectsForAppPolicyWithReload()
    {
        using var client = CreateAuthenticatedClient();

        string requestUri = "resourceregistry/api/v1/resource/app_brg_rrh-innrapportering/policy/subjects?reloadFromXacml=true";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
        {
        };

        httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);
        Paginated<AttributeMatchV2>? subjectMatch = await response.Content.ReadFromJsonAsync<Paginated<AttributeMatchV2>>(cancellationToken: CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(subjectMatch);
        Assert.Equal(13, subjectMatch.Items.Count());
    }

    /// <summary>
    /// Scenario: Get Policy rules for RRH innrapportering
    /// </summary>
    [Fact]
    public async Task GetpolicyRulesRRH()
    {
        using var client = CreateAuthenticatedClient();

        string requestUri = "resourceregistry/api/v1/resource/app_brg_rrh-innrapportering/policy/rules";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
        {
        };

        httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);
        string content = await response.Content.ReadAsStringAsync(CancellationToken);
        List<PolicyRule>? subjectMatch = await response.Content.ReadFromJsonAsync<List<PolicyRule>>(cancellationToken: CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(subjectMatch);
        Assert.Equal(238, subjectMatch.Count());
    }

    /// <summary>
    /// Scenario: Get Policy rules for RRH innrapportering
    /// </summary>
    [Fact]
    public async Task GetpolicyRightsRRH()
    {
        using var client = CreateAuthenticatedClient();

        string requestUri = "resourceregistry/api/v1/resource/app_brg_rrh-innrapportering/policy/rights";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
        {
        };

        httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);
        string content = await response.Content.ReadAsStringAsync(CancellationToken);
        List<PolicyRight>? policyRights = await response.Content.ReadFromJsonAsync<List<PolicyRight>>(cancellationToken: CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(policyRights);
        Assert.Equal(18, policyRights.Count());
        Assert.Equal(2, policyRights[0].SubjectTypes.Count());
        Assert.Equal("urn:altinn:org", policyRights[0].SubjectTypes.ToList()[0]);
        Assert.Equal("urn:altinn:rolecode", policyRights[0].SubjectTypes.ToList()[1]);
        Assert.Equal("instantiate;rrh-innrapportering;brg;c9e4c013f36877a54c6d92bab8dcb69c", policyRights[0].RightKey);
        Assert.Equal(2, policyRights[1].SubjectTypes.Count());
        Assert.Equal("urn:altinn:org", policyRights[1].SubjectTypes.ToList()[0]);
        Assert.Equal("urn:altinn:rolecode", policyRights[1].SubjectTypes.ToList()[1]);
        Assert.Equal("read;rrh-innrapportering;brg;52a1e8911c3a9d3a7d2b837ae29a0dd8", policyRights[1].RightKey);
    }

    /// <summary>
    /// Scenario: Reload subject resources for rrh-innlevering. App os imported to registry. Expects 12 subjects
    /// </summary>
    /// <returns></returns>
    [Fact]
    public async Task GetSubjectsForImportedAppPolicyWithReload()
    {
        ServiceResource resource = new ServiceResource()
        {
            Identifier = "app_brg_rrh-innrapportering",
            HasCompetentAuthority = new CompetentAuthority()
            {
                Organization = "974761076",
                Orgcode = "brg"
            }
        };

        await Repository.CreateResource(resource, CancellationToken);

        using var client = CreateAuthenticatedClient();

        string requestUri = "resourceregistry/api/v1/resource/app_brg_rrh-innrapportering/policy/subjects?reloadFromXacml=true";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
        {
        };

        httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);
        Paginated<AttributeMatchV2>? subjectMatch = await response.Content.ReadFromJsonAsync<Paginated<AttributeMatchV2>>(cancellationToken: CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(subjectMatch);
        Assert.Equal(13, subjectMatch.Items.Count());
    }



    /// <summary>
    /// Scenario: Reload subject resources for rrh-innlevering. Expects 12 subjects
    /// </summary>
    /// <returns></returns>
    [Fact]
    public async Task GetSubjectsForResourcePolicyWithReload()
    {
        ServiceResource resource = new ServiceResource()
        {
            Identifier = "altinn_access_management",
            HasCompetentAuthority = new CompetentAuthority()
            {
                Organization = "974761076",
                Orgcode = "digdir"
            }
        };

        await Repository.CreateResource(resource, CancellationToken);
        using var client = CreateAuthenticatedClient();

        string requestUri = "resourceregistry/api/v1/resource/altinn_access_management/policy/subjects?reloadFromXacml=true";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
        {
        };

        httpRequestMessage.Headers.Add("Accept", "application/json");
        httpRequestMessage.Headers.Add("ContentType", "application/json");

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);
        Paginated<AttributeMatchV2>? subjectMatch = await response.Content.ReadFromJsonAsync<Paginated<AttributeMatchV2>>(cancellationToken: CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(subjectMatch);
        Assert.Single(subjectMatch.Items);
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

    [Theory]
    [InlineData(" 974761076", "skd", HttpStatusCode.Created)]
    [InlineData("974761076 ", "skd", HttpStatusCode.Created)]
    [InlineData("974 761 076", "skd", HttpStatusCode.BadRequest)]
    [InlineData("991 825 827", "ttd", HttpStatusCode.BadRequest)]
    public async Task CreateResource_OrganizationNumberFormat(string organization, string orgCode, HttpStatusCode expected)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GetOrganizationNumberFormatToken(orgCode));

        ServiceResource resource = CreateOrganizationNumberFormatResource(organization, orgCode);

        string requestUri = "resourceregistry/api/v1/Resource/";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
        {
            Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
        };

        httpRequestMessage.Headers.Add("Accept", "application/json");
        httpRequestMessage.Headers.Add("ContentType", "application/json");

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

        await AssertOrganizationNumberFormatResult(response, expected, resource.Identifier!, organization);
    }

    [Theory]
    [InlineData(" 974761076", "skd", HttpStatusCode.OK)]
    [InlineData("974761076 ", "skd", HttpStatusCode.OK)]
    [InlineData("974 761 076", "skd", HttpStatusCode.BadRequest)]
    [InlineData("991 825 827", "ttd", HttpStatusCode.BadRequest)]
    public async Task UpdateResource_OrganizationNumberFormat(string organization, string orgCode, HttpStatusCode expected)
    {
        await Repository.CreateResource(CreateOrganizationNumberFormatResource(organization.Replace(" ", string.Empty), orgCode), CancellationToken);

        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GetOrganizationNumberFormatToken(orgCode));

        ServiceResource resource = CreateOrganizationNumberFormatResource(organization, orgCode);

        string requestUri = $"resourceregistry/api/v1/Resource/{resource.Identifier}";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Put, requestUri)
        {
            Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
        };

        httpRequestMessage.Headers.Add("Accept", "application/json");
        httpRequestMessage.Headers.Add("ContentType", "application/json");

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

        await AssertOrganizationNumberFormatResult(response, expected, resource.Identifier!, organization);
    }

    [Fact]
    public async Task CreateResource_AfterDelete_Created()
    {
        var client = CreateClient();
        string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        ServiceResource resource = CreateValidResource("recreated_after_delete");

        Assert.Equal(HttpStatusCode.Created, (await PostResource(client, resource)).StatusCode);
        ServiceResource? original = await Repository.GetResource(resource.Identifier!, null, CancellationToken);
        Assert.NotNull(original);

        // Delete through the repository; the API refuses deletes in the integrationtest environment.
        await Repository.DeleteResource(resource.Identifier!, CancellationToken);
        Assert.Null(await Repository.GetResource(resource.Identifier!, null, CancellationToken));

        resource.Title!["en"] = "Recreated";

        Assert.Equal(HttpStatusCode.Created, (await PostResource(client, resource)).StatusCode);

        ServiceResource? recreated = await Repository.GetResource(resource.Identifier!, null, CancellationToken);
        Assert.NotNull(recreated);
        Assert.Equal("Recreated", recreated.Title!["en"]);
        Assert.NotEqual(original.VersionId, recreated.VersionId);

        // The recreated resource is live again, so creating it once more is still a conflict.
        Assert.Equal(HttpStatusCode.Conflict, (await PostResource(client, resource)).StatusCode);
    }

    [Fact]
    public async Task DeleteResource_RemovesAccessListConnectionsAndPolicySubjects()
    {
        const string ResourceId = "deleted_with_access_list";
        Guid party = Guid.NewGuid();

        await Repository.CreateResource(CreateTestResource(ResourceId), CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects($"urn:altinn:resource:{ResourceId}", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);
        Guid accessListId = await ConnectAccessList("deleted-list", ResourceId, party);

        await ResourceRegistry.Delete(ResourceId, CancellationToken);

        Assert.Empty(await AccessListsRepository.GetMembershipsForPartiesAndResources([party], [ResourceId], CancellationToken));
        Assert.Empty(await ActiveSubjects(ResourceId));

        // The removal went through the access list, so the list is still consistent and can be changed.
        IAccessListAggregate? accessList = await AccessListsRepository.LoadAccessList(accessListId, CancellationToken);
        Assert.NotNull(accessList);
        Assert.False(accessList.TryGetResourceConnections(ResourceId, out _));
        accessList.AddMembers([Guid.NewGuid()]);
        await accessList.SaveChanges(CancellationToken);
    }

    [Fact]
    public async Task DeleteResource_RemovesConnectionsFromEveryAccessList()
    {
        const string ResourceId = "deleted_with_many_lists";
        const string OtherResourceId = "kept_with_many_lists";
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid other = Guid.NewGuid();

        await Repository.CreateResource(CreateTestResource(ResourceId), CancellationToken);
        await Repository.CreateResource(CreateTestResource(OtherResourceId), CancellationToken);
        await ConnectAccessList("many-lists-first", ResourceId, first);
        await ConnectAccessList("many-lists-second", ResourceId, second);
        await ConnectAccessList("many-lists-other", OtherResourceId, other);

        await ResourceRegistry.Delete(ResourceId, CancellationToken);

        Assert.Empty(await AccessListsRepository.GetMembershipsForPartiesAndResources([first], [ResourceId], CancellationToken));
        Assert.Empty(await AccessListsRepository.GetMembershipsForPartiesAndResources([second], [ResourceId], CancellationToken));
        Assert.Single(await AccessListsRepository.GetMembershipsForPartiesAndResources([other], [OtherResourceId], CancellationToken));
    }

    [Fact]
    public async Task CreateResource_AfterDelete_DoesNotInheritAccessListsOrPolicySubjects()
    {
        var client = CreateClient();
        string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        ServiceResource resource = CreateValidResource("recreated_without_leftovers");
        string resourceId = resource.Identifier!;
        Guid oldParty = Guid.NewGuid();
        Guid newParty = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Created, (await PostResource(client, resource)).StatusCode);
        await ConnectAccessList("old-list", resourceId, oldParty);
        await Repository.SetResourceSubjects(CreateResourceSubjects($"urn:altinn:resource:{resourceId}", ["urn:altinn:rolecode:r001"], "skd"), logPolicyChange: true, cancellationToken: CancellationToken);

        await ResourceRegistry.Delete(resourceId, CancellationToken);

        // Subjects written after the deletion, as by a policy upload that was in flight during it.
        await Repository.SetResourceSubjects(CreateResourceSubjects($"urn:altinn:resource:{resourceId}", ["urn:altinn:rolecode:r002"], "skd"), cancellationToken: CancellationToken);

        // Connected after the deletion, so it is set up for the new resource and is kept.
        await ConnectAccessList("new-list", resourceId, newParty);

        Assert.Equal(HttpStatusCode.Created, (await PostResource(client, resource)).StatusCode);

        Assert.Empty(await AccessListsRepository.GetMembershipsForPartiesAndResources([oldParty], [resourceId], CancellationToken));
        Assert.Single(await AccessListsRepository.GetMembershipsForPartiesAndResources([newParty], [resourceId], CancellationToken));
        Assert.Empty(await ActiveSubjects(resourceId));
    }

    [Fact]
    public async Task DeleteResource_CreateDuringDelete_WaitsForDeleteAndDoesNotSeeOldConnections()
    {
        const string ResourceId = "created_during_delete";
        Guid oldParty = Guid.NewGuid();

        await Repository.CreateResource(CreateTestResource(ResourceId), CancellationToken);
        await ConnectAccessList("create-race-old-list", ResourceId, oldParty);

        // Start a create while the delete is running. It has to wait for the delete to commit.
        Task? create = null;
        bool createFinishedDuringDelete = false;
        IResourceRegistryRepository repository = RepositoryWith(PoliciesRunning(async () =>
        {
            create = Repository.CreateResource(CreateTestResource(ResourceId), CancellationToken.None);
            createFinishedDuringDelete = await FinishesWithin(create, TimeSpan.FromSeconds(1));
        }));

        Assert.NotNull(await repository.DeleteResource(ResourceId, CancellationToken));

        Assert.NotNull(create);
        Assert.False(createFinishedDuringDelete);

        // The create revives the identifier after the delete, with the old connections gone.
        await create;
        Assert.NotNull(await Repository.GetResource(ResourceId, null, CancellationToken));
        Assert.Empty(await AccessListsRepository.GetMembershipsForPartiesAndResources([oldParty], [ResourceId], CancellationToken));
    }

    [Fact]
    public async Task DeleteResource_UpdateDuringDelete_WaitsAndFindsResourceDeleted()
    {
        const string ResourceId = "updated_during_delete";

        await Repository.CreateResource(CreateTestResource(ResourceId), CancellationToken);

        // A PUT that read the resource before the deletion writes while the delete is still running.
        Task<ServiceResource>? update = null;
        bool updateFinishedDuringDelete = false;
        IResourceRegistryRepository repository = RepositoryWith(PoliciesRunning(async () =>
        {
            update = Repository.UpdateResource(CreateTestResource(ResourceId), CancellationToken.None);
            updateFinishedDuringDelete = await FinishesWithin(update, TimeSpan.FromSeconds(1));
        }));

        Assert.NotNull(await repository.DeleteResource(ResourceId, CancellationToken));
        DateTimeOffset? deletedAt = await DeletedAt(ResourceId);

        Assert.NotNull(update);
        Assert.False(updateFinishedDuringDelete);
        Assert.Null(await update);
        Assert.Null(await Repository.GetResource(ResourceId, null, CancellationToken));
        Assert.NotNull(deletedAt);
        Assert.Equal(deletedAt, await DeletedAt(ResourceId));
    }

    [Fact]
    public async Task UpdateResource_DeletedResource_WritesNothingAndKeepsDeletionTime()
    {
        const string ResourceId = "updated_after_delete";

        await Repository.CreateResource(CreateTestResource(ResourceId), CancellationToken);
        await Repository.DeleteResource(ResourceId, CancellationToken);
        DateTimeOffset? deletedAt = await DeletedAt(ResourceId);

        Assert.Null(await Repository.UpdateResource(CreateTestResource(ResourceId), CancellationToken));
        Assert.Null(await Repository.GetResource(ResourceId, null, CancellationToken));
        Assert.NotNull(deletedAt);
        Assert.Equal(deletedAt, await DeletedAt(ResourceId));
    }

    [Fact]
    public async Task DeleteResource_PolicyDeleteFails_RollsBackEverythingAndCanBeRetried()
    {
        const string ResourceId = "policy_delete_fails";
        Guid party = Guid.NewGuid();

        await Repository.CreateResource(CreateTestResource(ResourceId), CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects($"urn:altinn:resource:{ResourceId}", ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);
        await ConnectAccessList("policy-delete-fails-list", ResourceId, party);

        var failing = new Mock<IPolicyRepository>();
        failing
            .Setup(r => r.TryDeletePolicyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        await Assert.ThrowsAsync<AccessManagementUpdateException>(() => RepositoryWith(failing.Object).DeleteResource(ResourceId, CancellationToken));

        // The policy delete runs after the connections are removed. The whole deletion was rolled
        // back, so the resource still has its connections and its subjects.
        Assert.NotNull(await Repository.GetResource(ResourceId, null, CancellationToken));
        Assert.Null(await DeletedAt(ResourceId));
        Assert.Single(await AccessListsRepository.GetMembershipsForPartiesAndResources([party], [ResourceId], CancellationToken));
        Assert.Single(await ActiveSubjects(ResourceId));

        // Retrying the delete completes it.
        await ResourceRegistry.Delete(ResourceId, CancellationToken);

        Assert.Null(await Repository.GetResource(ResourceId, null, CancellationToken));
        Assert.Empty(await AccessListsRepository.GetMembershipsForPartiesAndResources([party], [ResourceId], CancellationToken));
        Assert.Empty(await ActiveSubjects(ResourceId));
    }

    [Fact]
    public async Task DeleteResource_DeletesPolicyOnce()
    {
        const string ResourceId = "delete_deletes_policy";

        await Repository.CreateResource(CreateTestResource(ResourceId), CancellationToken);

        Mock<IPolicyRepository> policies = Policies();
        IResourceRegistryRepository repository = RepositoryWith(policies.Object);

        Assert.NotNull(await repository.DeleteResource(ResourceId, CancellationToken));
        policies.Verify(r => r.TryDeletePolicyAsync(ResourceId, It.IsAny<CancellationToken>()), Times.Once);

        // Nothing is left to delete, so the policy is not touched again.
        Assert.Null(await repository.DeleteResource(ResourceId, CancellationToken));
        policies.Verify(r => r.TryDeletePolicyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateResource_AfterDelete_DeletesLeftoverPolicy()
    {
        const string ResourceId = "recreated_deletes_leftover_policy";

        await Repository.CreateResource(CreateTestResource(ResourceId), CancellationToken);
        await Repository.DeleteResource(ResourceId, CancellationToken);

        // A policy upload that was in flight during the deletion can write the blob after the
        // deletion removed it, so the create removes it again.
        Mock<IPolicyRepository> policies = Policies();

        await RepositoryWith(policies.Object).CreateResource(CreateTestResource(ResourceId), CancellationToken);

        Assert.NotNull(await Repository.GetResource(ResourceId, null, CancellationToken));
        policies.Verify(r => r.TryDeletePolicyAsync(ResourceId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateResource_NotRevived_KeepsPolicy()
    {
        const string ResourceId = "created_keeps_policy";

        Mock<IPolicyRepository> policies = Policies();
        IResourceRegistryRepository repository = RepositoryWith(policies.Object);

        // A new identifier has no policy to remove.
        await repository.CreateResource(CreateTestResource(ResourceId), CancellationToken);

        // Creating a live resource again is a conflict, and must not remove the live resource's policy.
        PostgresException conflict = await Assert.ThrowsAsync<PostgresException>(() => repository.CreateResource(CreateTestResource(ResourceId), CancellationToken));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, conflict.SqlState);

        policies.Verify(r => r.TryDeletePolicyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateResource_AfterDelete_PolicyDeleteFails_StaysDeletedAndCanBeRetried()
    {
        const string ResourceId = "recreate_policy_delete_fails";

        await Repository.CreateResource(CreateTestResource(ResourceId), CancellationToken);
        await Repository.DeleteResource(ResourceId, CancellationToken);

        var failing = new Mock<IPolicyRepository>();
        failing
            .Setup(r => r.TryDeletePolicyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        await Assert.ThrowsAsync<AccessManagementUpdateException>(() => RepositoryWith(failing.Object).CreateResource(CreateTestResource(ResourceId), CancellationToken));

        // The creation was rolled back, so the old policy is never served for a live resource.
        Assert.Null(await Repository.GetResource(ResourceId, null, CancellationToken));
        Assert.NotNull(await DeletedAt(ResourceId));

        Mock<IPolicyRepository> policies = Policies();

        await RepositoryWith(policies.Object).CreateResource(CreateTestResource(ResourceId), CancellationToken);

        Assert.NotNull(await Repository.GetResource(ResourceId, null, CancellationToken));
        policies.Verify(r => r.TryDeletePolicyAsync(ResourceId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteResource_SubjectChangedDuringDelete_TombstonesAreAfterIt()
    {
        const string ResourceId = "subjects_paged_during_delete";
        const string OtherResourceId = "subjects_changed_during_delete";
        string resourceUrn = $"urn:altinn:resource:{ResourceId}";
        string otherResourceUrn = $"urn:altinn:resource:{OtherResourceId}";

        await Repository.CreateResource(CreateTestResource(ResourceId), CancellationToken);
        await Repository.CreateResource(CreateTestResource(OtherResourceId), CancellationToken);
        await Repository.SetResourceSubjects(CreateResourceSubjects(resourceUrn, ["urn:altinn:rolecode:r001"], "ttd"), logPolicyChange: true, cancellationToken: CancellationToken);

        // Another resource's subjects change and commit while the delete is running.
        IResourceRegistryRepository repository = RepositoryWith(PoliciesRunning(async () =>
            await Repository.SetResourceSubjects(CreateResourceSubjects(otherResourceUrn, ["urn:altinn:rolecode:r002"], "ttd"), logPolicyChange: true)));

        Assert.NotNull(await repository.DeleteResource(ResourceId, CancellationToken));

        // A reader that has paged up to that change must still find the tombstones after it.
        UpdatedResourceSubject otherChange = Assert.Single(
            await Repository.FindUpdatedResourceSubjects(DateTimeOffset.MinValue, 1000, cancellationToken: CancellationToken),
            s => s.ResourceUrn.ToString() == otherResourceUrn);
        List<UpdatedResourceSubject> afterOtherChange = await Repository.FindUpdatedResourceSubjects(otherChange.UpdatedAt, 1000, (otherChange.ResourceUrn, otherChange.SubjectUrn), CancellationToken);

        UpdatedResourceSubject tombstone = Assert.Single(afterOtherChange, s => s.ResourceUrn.ToString() == resourceUrn);
        Assert.True(tombstone.Deleted);
    }

    [Fact]
    public async Task DeleteResource_AccessListChangedDuringDelete_ChangeWaitsForDelete()
    {
        const string ResourceId = "list_changed_during_delete";
        Guid party = Guid.NewGuid();

        await Repository.CreateResource(CreateTestResource(ResourceId), CancellationToken);
        Guid accessListId = await ConnectAccessList("changed-during-delete", ResourceId, party);

        // Another change to the list is saved while the delete is running. The delete has locked the
        // list, so that save has to wait until the delete commits.
        Task? change = null;
        bool changeFinishedDuringDelete = false;
        IResourceRegistryRepository repository = RepositoryWith(PoliciesRunning(async () =>
        {
            IAccessListAggregate? concurrent = await AccessListsRepository.LoadAccessList(accessListId);
            concurrent!.AddMembers([Guid.NewGuid()]);
            change = concurrent.SaveChanges();
            changeFinishedDuringDelete = await FinishesWithin(change, TimeSpan.FromSeconds(1));
        }));

        Assert.NotNull(await repository.DeleteResource(ResourceId, CancellationToken));

        Assert.NotNull(change);
        Assert.False(changeFinishedDuringDelete);

        // The other change was based on the list as it was before the delete, so it is refused
        // rather than written on top of the removal.
        await Assert.ThrowsAnyAsync<Exception>(() => change);

        IAccessListAggregate? accessList = await AccessListsRepository.LoadAccessList(accessListId, CancellationToken);
        Assert.NotNull(accessList);
        Assert.False(accessList.TryGetResourceConnections(ResourceId, out _));
        Assert.Empty(await AccessListsRepository.GetMembershipsForPartiesAndResources([party], [ResourceId], CancellationToken));
    }

    [Fact]
    public async Task Migration_RemovesConnectionsToResourcesDeletedEarlier()
    {
        const string DeletedId = "migration_deleted_resource";
        const string LiveId = "migration_live_resource";
        Guid staleParty = Guid.NewGuid();
        Guid laterParty = Guid.NewGuid();
        Guid liveParty = Guid.NewGuid();

        await Repository.CreateResource(CreateTestResource(DeletedId), CancellationToken);
        await Repository.CreateResource(CreateTestResource(LiveId), CancellationToken);

        // Connected well before the deletion, so the test does not depend on the app and database clocks agreeing.
        TimeProvider.Advance(TimeSpan.FromHours(-1));
        Guid staleListId = await ConnectAccessList("migration-stale-list", DeletedId, staleParty);
        await ConnectAccessList("migration-live-list", LiveId, liveParty);
        TimeProvider.Advance(TimeSpan.FromHours(2));

        // A resource deleted before deletes removed access list connections: the connection is still there.
        NpgsqlDataSource db = Services.GetRequiredService<NpgsqlDataSource>();
        await using (NpgsqlCommand delete = db.CreateCommand(
            """
            DELETE FROM resourceregistry.resources WHERE identifier = @identifier;
            UPDATE resourceregistry.resource_identifier SET deleted = true, last_changed = now() WHERE identifier = @identifier;
            """))
        {
            delete.Parameters.AddWithValue("identifier", DeletedId);
            await delete.ExecuteNonQueryAsync(CancellationToken);
        }

        // Connected after the deletion, so it is kept for a resource created later.
        await ConnectAccessList("migration-later-list", DeletedId, laterParty);

        await using (NpgsqlCommand migration = db.CreateCommand(await ReadMigration("01-remove-connections-to-deleted-resources.sql")))
        {
            await migration.ExecuteNonQueryAsync(CancellationToken);
        }

        Assert.Empty(await AccessListsRepository.GetMembershipsForPartiesAndResources([staleParty], [DeletedId], CancellationToken));
        Assert.Single(await AccessListsRepository.GetMembershipsForPartiesAndResources([laterParty], [DeletedId], CancellationToken));
        Assert.Single(await AccessListsRepository.GetMembershipsForPartiesAndResources([liveParty], [LiveId], CancellationToken));

        // The removal is recorded as an event, so the list loads without the connection and can still be changed.
        IAccessListAggregate? staleList = await AccessListsRepository.LoadAccessList(staleListId, CancellationToken);
        Assert.NotNull(staleList);
        Assert.False(staleList.TryGetResourceConnections(DeletedId, out _));
        staleList.AddMembers([Guid.NewGuid()]);
        await staleList.SaveChanges(CancellationToken);
    }

    private IAccessListsRepository AccessListsRepository => Services.GetRequiredService<IAccessListsRepository>();

    private IResourceRegistry ResourceRegistry => Services.GetRequiredService<IResourceRegistry>();

    // The registered repository, but with its own policy repository.
    private IResourceRegistryRepository RepositoryWith(IPolicyRepository policies)
        => (IResourceRegistryRepository)ActivatorUtilities.CreateInstance(Services, Repository.GetType(), policies);

    private static Mock<IPolicyRepository> Policies()
    {
        var policies = new Mock<IPolicyRepository>();
        policies
            .Setup(r => r.TryDeletePolicyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        return policies;
    }

    // Runs duringDelete when the repository deletes the policy. In a resource deletion that is after
    // the access list connections are removed and before the deletion commits, while the identifier
    // and the access lists are still locked.
    private static IPolicyRepository PoliciesRunning(Func<Task> duringDelete)
    {
        var policies = new Mock<IPolicyRepository>();
        policies
            .Setup(r => r.TryDeletePolicyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                await duringDelete();
                return true;
            });
        return policies.Object;
    }

    private async Task<DateTimeOffset?> DeletedAt(string resourceId)
    {
        await using NpgsqlCommand cmd = Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "SELECT last_changed FROM resourceregistry.resource_identifier WHERE identifier = @identifier AND deleted");
        cmd.Parameters.AddWithValue("identifier", resourceId);
        return await cmd.ExecuteScalarAsync() is DateTime deletedAt ? new DateTimeOffset(deletedAt, TimeSpan.Zero) : null;
    }

    private static async Task<string> ReadMigration(string fileName)
    {
        var assembly = typeof(ResourceRegistryDependencyInjectionExtensions).Assembly;
        string name = assembly.GetManifestResourceNames().Single(n => n.EndsWith("." + fileName, StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
        return await reader.ReadToEndAsync();
    }

    private static async Task<bool> FinishesWithin(Task task, TimeSpan timeout)
    {
        return await Task.WhenAny(task, Task.Delay(timeout)) == task;
    }

    private async Task<Guid> ConnectAccessList(string identifier, string resourceId, Guid member)
    {
        IAccessListAggregate accessList = await AccessListsRepository.CreateAccessList("skd", identifier, identifier, identifier);
        accessList.AddResourceConnection(resourceId, []);
        accessList.AddMembers([member]);
        await accessList.SaveChanges();
        return accessList.Id;
    }

    private async Task<IEnumerable<AttributeMatchV2>> ActiveSubjects(string resourceId)
    {
        List<ResourceSubjects> resourceSubjects = await Repository.FindSubjectsForResources([$"urn:altinn:resource:{resourceId}"]);
        return resourceSubjects.SelectMany(r => r.Subjects ?? []);
    }

    private static ServiceResource CreateValidResource(string identifier)
    {
        return new ServiceResource()
        {
            Identifier = identifier,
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
    }

    private static Task<HttpResponseMessage> PostResource(HttpClient client, ServiceResource resource)
    {
        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, "resourceregistry/api/v1/Resource/")
        {
            Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
        };

        httpRequestMessage.Headers.Add("Accept", "application/json");
        return client.SendAsync(httpRequestMessage);
    }

    [Fact]
    public async Task SearchResources_Ok()
    {
        await LoadTestData();

        var client = CreateClient();
        string requestUri = "resourceregistry/api/v1/Resource/Search?Id=korrespondanse-fra-sivilforsvaret";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
        {
        };

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

        string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
        List<ServiceResource>? resource = JsonSerializer.Deserialize<List<ServiceResource>>(responseContent, _jsonOptions) as List<ServiceResource>;

        Assert.NotNull(resource);
        Assert.Single(resource);
    }

    [Fact]
    public async Task SearchResources_ByOrgCode_Ok()
    {
        await LoadTestData();

        var client = CreateClient();
        string requestUri = "resourceregistry/api/v1/Resource/Search?OrgCode=dsb";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
        {
        };

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

        string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
        List<ServiceResource>? resources = JsonSerializer.Deserialize<List<ServiceResource>>(responseContent, _jsonOptions) as List<ServiceResource>;

        Assert.NotNull(resources);
        Assert.NotEmpty(resources);
        Assert.All(resources, r => Assert.Equal("dsb", r.HasCompetentAuthority?.Orgcode, ignoreCase: true));
    }

    [Fact]
    public async Task SearchResources_ByOrgCode_NoMatch()
    {
        await LoadTestData();

        var client = CreateClient();
        string requestUri = "resourceregistry/api/v1/Resource/Search?OrgCode=nonexistentorg";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
        {
        };

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

        string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
        List<ServiceResource>? resources = JsonSerializer.Deserialize<List<ServiceResource>>(responseContent, _jsonOptions) as List<ServiceResource>;

        Assert.NotNull(resources);
        Assert.Empty(resources);
    }

    [Fact]
    public async Task SearchResources_ByOrganizationId_Ok()
    {
        await LoadTestData();

        var client = CreateClient();
        string requestUri = "resourceregistry/api/v1/Resource/Search?OrganizationId=974760983";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
        {
        };

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

        string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
        List<ServiceResource>? resources = JsonSerializer.Deserialize<List<ServiceResource>>(responseContent, _jsonOptions) as List<ServiceResource>;

        Assert.NotNull(resources);
        Assert.NotEmpty(resources);
        Assert.All(resources, r => Assert.Equal("974760983", r.HasCompetentAuthority?.Organization));
    }

    [Fact]
    public async Task SearchResources_ByOrganizationId_NoMatch()
    {
        await LoadTestData();

        var client = CreateClient();
        string requestUri = "resourceregistry/api/v1/Resource/Search?OrganizationId=000000000";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
        {
        };

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

        string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
        List<ServiceResource>? resources = JsonSerializer.Deserialize<List<ServiceResource>>(responseContent, _jsonOptions) as List<ServiceResource>;

        Assert.NotNull(resources);
        Assert.Empty(resources);
    }

    /// <summary>
    /// Scenario: Search for resources by ServiceEditionVersion reference
    /// This is relevant when migrating consents from Altinn 2 to Altinn 3 where the consent is tied to a specific version of a service edition
    /// The goal is to find the correct 
    /// </summary>
    /// <returns></returns>
    [Fact]
    public async Task SearchResources_ServiceEditionVersion_Ok()
    {
        await LoadTestDataWithUpdates();

        var client = CreateClient();
        string requestUri = "resourceregistry/api/v1/Resource/Search?reference=7846";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
        {
        };

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

        string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
        List<ServiceResource>? matchingResources = JsonSerializer.Deserialize<List<ServiceResource>>(responseContent, _jsonOptions) as List<ServiceResource>;

        Assert.NotNull(matchingResources);
        Assert.Single(matchingResources);

        Assert.Equal("skd-migrert-4628-1", matchingResources[0].Identifier);

        // This is the old version of the resource that is found when searching on a given reference.
        ServiceResource resource = matchingResources[0];

        Assert.NotNull(resource.ResourceReferences);
        Assert.Equal(3, resource.ResourceReferences.Count);
        Assert.Contains(resource.ResourceReferences, r => r.ReferenceType == ReferenceType.ServiceEditionVersion && r.Reference == "7846");
        Assert.True(resource.VersionId > 1, "Expected resource to be an updated version");

        string requestUriAllResources = "resourceregistry/api/v1/Resource/Search";
        HttpRequestMessage httpRequestMessageAllResources = new HttpRequestMessage(HttpMethod.Get, requestUriAllResources)
        {
        };
        HttpResponseMessage responseAllResources = await client.SendAsync(httpRequestMessageAllResources, CancellationToken);
        string responseContentAllResources = await responseAllResources.Content.ReadAsStringAsync(CancellationToken);
        List<ServiceResource>? allResources = JsonSerializer.Deserialize<List<ServiceResource>>(responseContentAllResources, _jsonOptions) as List<ServiceResource>;

        Assert.NotNull(allResources);
        Assert.True(allResources.Count > 1, "Expected multiple resources in test data");

        // The old version of the resource should not be returned when searching without reference, but the new version should
        Assert.DoesNotContain(allResources, r => r.Identifier == "skd-migrert-4628-1" && r.VersionId == resource.VersionId);
        Assert.Contains(allResources, r => r.Identifier == "skd-migrert-4628-1" && r.VersionId > resource.VersionId);
    }

    [Fact]
    public async Task GetResource_skd_migrert_4628_1_OK()
    {
        await LoadTestDataWithUpdates();
        var client = CreateClient();
        string requestUriSearch = "resourceregistry/api/v1/Resource/Search?reference=7846";

        HttpRequestMessage httpRequestMessageSearch = new HttpRequestMessage(HttpMethod.Get, requestUriSearch)
        {
        };

        HttpResponseMessage responseSearch = await client.SendAsync(httpRequestMessageSearch, CancellationToken);

        string responseContentSearch = await responseSearch.Content.ReadAsStringAsync(CancellationToken);
        List<ServiceResource>? matchingResources = JsonSerializer.Deserialize<List<ServiceResource>>(responseContentSearch, _jsonOptions) as List<ServiceResource>;

        Assert.NotNull(matchingResources);
        Assert.Single(matchingResources);
        Assert.Equal("skd-migrert-4628-1", matchingResources[0].Identifier);

        ServiceResource oldVersion = matchingResources[0];

        string requestUri = "resourceregistry/api/v1/Resource/skd-migrert-4628-1";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
        {
        };

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

        string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
        ServiceResource? resource = JsonSerializer.Deserialize<ServiceResource>(responseContent, _jsonOptions) as ServiceResource;

        Assert.NotNull(resource);
        Assert.Equal("skd-migrert-4628-1", resource.Identifier);
        Assert.True(resource.VersionId > oldVersion.VersionId, "Expected resource to be an updated version");

        // Try getting the resource again but now with the version id to get the old version

        string requestUriWithVersion = $"resourceregistry/api/v1/Resource/skd-migrert-4628-1?versionId={oldVersion.VersionId}";
        HttpRequestMessage httpRequestMessageWithVersion = new HttpRequestMessage(HttpMethod.Get, requestUriWithVersion)
        {
        };
        HttpResponseMessage responseWithVersion = await client.SendAsync(httpRequestMessageWithVersion, CancellationToken);
        string responseContentWithVersion = await responseWithVersion.Content.ReadAsStringAsync(CancellationToken);
        ServiceResource? resourceWithVersion = JsonSerializer.Deserialize<ServiceResource>(responseContentWithVersion, _jsonOptions) as ServiceResource;
        Assert.NotNull(resourceWithVersion);
        Assert.Equal("skd-migrert-4628-1", resourceWithVersion.Identifier);
        Assert.Equal(oldVersion.VersionId, resourceWithVersion.VersionId);

        // Try getting a non existing version
        string requestUriWithNonExistingVersion = $"resourceregistry/api/v1/Resource/skd-migrert-4628-1?versionId=9999";
        HttpRequestMessage httpRequestMessageWithNonExistingVersion = new HttpRequestMessage(HttpMethod.Get, requestUriWithNonExistingVersion)
        {
        };
        HttpResponseMessage responseWithNonExistingVersion = await client.SendAsync(httpRequestMessageWithNonExistingVersion, CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, responseWithNonExistingVersion.StatusCode);
    }

    /// <summary>
    /// Scenario: Update existing resource
    /// Expects: 200 OK and version incremented
    /// </summary>
    /// <returns></returns>
    [Fact]
    public async Task UpdateResource_Ok()
    {
        var client = CreateClient();
        string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        ServiceResource resource = new ServiceResource()
        {
            Identifier = "superdupertjenestene",
            CreatedAt = DateTimeOffset.UnixEpoch,
            UpdatedAt = DateTimeOffset.UnixEpoch,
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


        string getRequestUri = "resourceregistry/api/v1/Resource/superdupertjenestene";


        HttpRequestMessage httpGetRequestMessage = new HttpRequestMessage(HttpMethod.Get, getRequestUri)
        {
        };

        HttpResponseMessage responseGet = await client.SendAsync(httpGetRequestMessage, CancellationToken);

        Assert.Equal(HttpStatusCode.OK, responseGet.StatusCode);

        ServiceResource? createdResource = JsonSerializer.Deserialize<ServiceResource>(await responseGet.Content.ReadAsStringAsync(CancellationToken), _jsonOptions) as ServiceResource;

        Assert.NotNull(createdResource);
        Assert.NotNull(createdResource.CreatedAt);
        Assert.NotEqual(DateTimeOffset.UnixEpoch, createdResource.CreatedAt);
        Assert.Equal(createdResource.CreatedAt, createdResource.UpdatedAt);

        ServiceResource updatedresource = new ServiceResource()
        {
            Identifier = "superdupertjenestene",
            CreatedAt = DateTimeOffset.UnixEpoch,
            UpdatedAt = DateTimeOffset.UnixEpoch,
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
        string updateRequestUri = "resourceregistry/api/v1/Resource/superdupertjenestene";

        HttpRequestMessage httpupdateRequestMessage = new HttpRequestMessage(HttpMethod.Put, updateRequestUri)
        {
            Content = new StringContent(JsonSerializer.Serialize(updatedresource), Encoding.UTF8, "application/json")
        };

        httpupdateRequestMessage.Headers.Add("Accept", "application/json");
        httpupdateRequestMessage.Headers.Add("ContentType", "application/json");

        HttpResponseMessage responseUpdate = await client.SendAsync(httpupdateRequestMessage, CancellationToken);

        Assert.Equal(HttpStatusCode.OK, responseUpdate.StatusCode);


        HttpRequestMessage httpGetUpdatedResource = new HttpRequestMessage(HttpMethod.Get, getRequestUri)
        {
        };

        HttpResponseMessage responseGetUpdated = await client.SendAsync(httpGetUpdatedResource, CancellationToken);

        Assert.Equal(HttpStatusCode.OK, responseGetUpdated.StatusCode);

        ServiceResource? updatedResource = JsonSerializer.Deserialize<ServiceResource>(await responseGetUpdated.Content.ReadAsStringAsync(CancellationToken), _jsonOptions) as ServiceResource;

        Assert.NotNull(updatedResource);

        Assert.Equal(createdResource.VersionId + 1, updatedResource.VersionId);
        Assert.Equal(createdResource.CreatedAt, updatedResource.CreatedAt);
        Assert.True(updatedResource.UpdatedAt > createdResource.UpdatedAt);
    }

    [Fact]
    public async Task ResourceListWithMultpleVersionsReturnCorrect()
    {
        await LoadTestDataWithUpdates();
        var client = CreateClient();
        string requestUri = "resourceregistry/api/v1/Resource/resourcelist?includeApps=false";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri)
        {
        };

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

        string responseContent = await response.Content.ReadAsStringAsync(CancellationToken);
        List<ServiceResource>? resource = JsonSerializer.Deserialize<List<ServiceResource>>(responseContent, _jsonOptions) as List<ServiceResource>;

        Assert.NotNull(resource);
        Assert.Equal(6, resource.Count);

        ServiceResource? skd_maskinportenSchema = resource.FirstOrDefault(r => r.ResourceReferences != null && r.ResourceReferences.Any(r => r.Reference != null && r.Reference.Contains("folkeregister:deling/finans")));
        Assert.NotNull(skd_maskinportenSchema);
        Assert.NotNull(skd_maskinportenSchema.RightDescription);
        Assert.Equal("This service allows you to delegate your access to The national Population Register information to a provider. Once the delegation has been completed, the provider will be notified that they can use the services available within the rights", skd_maskinportenSchema.RightDescription["en"]);
        Assert.Equal("Denne tjenesten gir deg mulighet for å delegere din tilgang til folkeregisteropplysninger til en  leverandør. Når delegeringen er utført, vil leverandøren motta melding om at de på vegne av din virksomhet kan benyttet de tjenester som er ti", skd_maskinportenSchema.RightDescription["nb"]);
        Assert.Equal("Denne tenesta gir deg moglegheit for å delegera tilgangen din til folkeregisteropplysningar til ein leverandør. Når delegeringen er utførte, vil leverandøren få melding om at dei på vegner av verksemda di kan nytta dei tenestene som er tilg", skd_maskinportenSchema.RightDescription["nn"]);
        Assert.True(skd_maskinportenSchema.VersionId > 4);
    }

    /// <summary>
    /// ID Contains caps A
    /// </summary>
    /// <returns></returns>
    [Fact]
    public async Task CreateResource_InvalidId()
    {
        var client = CreateClient();
        string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        ServiceResource resource = new ServiceResource()
        {
            Identifier = "Asuperdupertjenestene",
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
        Assert.Contains("Invalid id. Only a-z and 0-9 is allowed", content);
    }

    [Fact]
    public async Task CreateResource_ThoShortIdId()
    {
        var client = CreateClient();
        string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        ServiceResource resource = new ServiceResource()
        {
            Identifier = "a12",
            Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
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
        Assert.Contains("Invalid id. Only a-z and 0-9 is allowed", content);
    }

    [Fact]
    public async Task CreateResource_Forbidden_NotResourceOwner()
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
                Organization = "991825827",
                Orgcode = "digdir",
            },
            ResourceType = ResourceType.GenericAccessResource
        };

        string requestUri = "resourceregistry/api/v1/Resource/";

        HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, requestUri)
        {
            Content = new StringContent(JsonSerializer.Serialize(resource), Encoding.UTF8, "application/json")
        };

        httpRequestMessage.Headers.Add("Accept", "application/json");
        httpRequestMessage.Headers.Add("ContentType", "application/json");

        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateResource_AdminScope_OK_NotResourceOwner()
    {
        var client = CreateClient();
        string token = PrincipalUtil.GetOrgToken("digdir", "991825827", "altinn:resourceregistry/resource.admin");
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
            ResourceType = ResourceType.GenericAccessResource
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
    public async Task Export_OK()
    {
        await LoadTestDataWithUpdates();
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
        Assert.Contains("Skattegrunnlag latest version", responseContent);
    }

    [Fact]
    public async Task Export_ContactPoints_AreExportedAsCvContactPoint()
    {
        await LoadTestDataWithUpdates();
        var client = CreateClient();
        string requestUri = "resourceregistry/api/v1/Resource/export";

        HttpResponseMessage response = await client.GetAsync(requestUri, CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        IGraph graph = RdfTestHelper.ParseTurtle(await response.Content.ReadAsStringAsync(CancellationToken));

        // A single contact point with a category and an email, other fields stored as ""
        INode dsbContactPoint = Assert.Single(RdfTestHelper.GetContactPoints(graph, "korrespondanse-fra-sivilforsvaret"));
        RdfTestHelper.AssertCategory(graph, dsbContactPoint, "Brukerstøtte");
        RdfTestHelper.AssertLiteral(graph, dsbContactPoint, RdfTestHelper.Email, "postmottak@dsb.no");
        RdfTestHelper.AssertAbsent(graph, dsbContactPoint, RdfTestHelper.Telephone);
        RdfTestHelper.AssertAbsent(graph, dsbContactPoint, RdfTestHelper.ContactPage);

        // Three contact points, one of them stored with a leading space in the email
        List<INode> digdirContactPoints = RdfTestHelper.GetContactPoints(graph, "eformidling-dpo-meldingsutveksling");
        Assert.Equal(3, digdirContactPoints.Count);
        List<ILiteralNode> digdirEmails = digdirContactPoints
            .SelectMany(cp => RdfTestHelper.GetObjects(graph, cp, RdfTestHelper.Email))
            .Cast<ILiteralNode>()
            .ToList();
        Assert.Equal(3, digdirEmails.Count);
        Assert.All(digdirEmails, l => Assert.Equal(l.Value.Trim(), l.Value));

        // Contact page stored without a scheme is not a valid IRI, so only the category remains
        INode skdContactPoint = Assert.Single(RdfTestHelper.GetContactPoints(graph, "ske-innrapportering-boligsameie"));
        RdfTestHelper.AssertCategory(graph, skdContactPoint, "Innrapportering");
        RdfTestHelper.AssertAbsent(graph, skdContactPoint, RdfTestHelper.ContactPage);
    }

    /// <summary>
    /// Scenario: Create an app resource and store a policy with org/app XACML attributes.
    /// This tests the fix for issue #730 where app policies using urn:altinn:org and urn:altinn:app
    /// should be accepted instead of requiring urn:altinn:resource.
    /// </summary>
    [Fact]
    public async Task StoreAppPolicy_WithOrgAndAppAttributes_ShouldSucceed()
    {
        // Arrange - Create the app resource
        ServiceResource resource = new ServiceResource()
        {
            Identifier = "app_brg_rrh-innrapportering",
            Title = new Dictionary<string, string> { { "en", "BRG RRH Reporting" }, { "nb", "BRG RRH Innrapportering" }, { "nn", "BRG RRH Innrapportering" } },
            Description = new Dictionary<string, string> { { "en", "App for reporting" }, { "nb", "App for innrapportering" }, { "nn", "App for innrapportering" } },
            ResourceType = ResourceType.AltinnApp,
            HasCompetentAuthority = new CompetentAuthority()
            {
                Organization = "974761076",
                Orgcode = "brg"
            },
            ResourceReferences = new List<ResourceReference>
            {
                new()
                {
                    ReferenceSource = ReferenceSource.Altinn3,
                    ReferenceType = ReferenceType.ApplicationId,
                    Reference = "brg/rrh-innrapportering"
                }
            }
        };

        await Repository.CreateResource(resource, CancellationToken);

        // Arrange - Prepare policy file upload
        using var client = CreateClient();
        string token = PrincipalUtil.GetOrgToken("brg", "974761076", "altinn:resourceregistry/resource.write");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        string fileName = "policy.xml";
        string filePath = "Data/AppPolicies/brg/rrh-innrapportering/policy.xml";

        Uri requestUri = new Uri($"resourceregistry/api/v1/Resource/{resource.Identifier}/policy", UriKind.Relative);

        ByteArrayContent fileContent = new ByteArrayContent(File.ReadAllBytes(filePath));
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");

        MultipartFormDataContent content = new();
        content.Add(fileContent, "policyFile", fileName);

        HttpRequestMessage httpRequestMessage = new() { Method = HttpMethod.Post, RequestUri = requestUri, Content = content };
        httpRequestMessage.Headers.Add("ContentType", "multipart/form-data");

        // Act - Store the policy (this should succeed with org/app attributes)
        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

        // Assert - Policy should be stored successfully
        if (response.StatusCode != HttpStatusCode.Created)
        {
            string errorContent = await response.Content.ReadAsStringAsync(CancellationToken);
            Assert.Fail($"Expected Created but got {response.StatusCode}. Error: {errorContent}");
        }
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        // Verify subjects were extracted from the policy
        requestUri = new Uri($"resourceregistry/api/v1/resource/{resource.Identifier}/policy/subjects", UriKind.Relative);

        httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri);
        httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage subjectsResponse = await client.SendAsync(httpRequestMessage, CancellationToken);
        Paginated<AttributeMatchV2>? subjectMatch = await subjectsResponse.Content.ReadFromJsonAsync<Paginated<AttributeMatchV2>>(cancellationToken: CancellationToken);

        Assert.Equal(HttpStatusCode.OK, subjectsResponse.StatusCode);
        Assert.NotNull(subjectMatch);
        Assert.True(subjectMatch.Items.Count() > 0, "Policy should contain subjects");
    }

    /// <summary>
    /// Scenario: Create an app resource and store a policy with org/app XACML attributes.
    /// This tests the fix for issue #730 where app policies using urn:altinn:org and urn:altinn:app
    /// should be accepted instead of requiring urn:altinn:resource.
    /// </summary>
    [Fact]
    public async Task UpdateAppPolicyForAppNotStoredInResourceRegistry_ShouldSucceed()
    {
        // Arrange - Create the app resource
        ServiceResource resource = new ServiceResource()
        {
            Identifier = "app_skd_a2-4223-160201",
            Title = new Dictionary<string, string> { { "en", "RF-0005 Value Added Tax return - reverse tax liability" }, { "nb", "RF-0005 Skattemelding for merverdiavgift - omvendt avgiftsplikt" }, { "nn", "RF-0005 Skattemelding for meirverdiavgift – omvendt avgiftsplikt" } },
            Description = new Dictionary<string, string> { { "en", "App for reporting" }, { "nb", "App for innrapportering" }, { "nn", "App for innrapportering" } },
            ResourceType = ResourceType.AltinnApp,
            HasCompetentAuthority = new CompetentAuthority()
            {
                Organization = "974761076",
                Orgcode = "skd"
            },
            ResourceReferences = new List<ResourceReference>
            {
                new()
                {
                    ReferenceSource = ReferenceSource.Altinn2,
                    ReferenceType = ReferenceType.ApplicationId,
                    Reference = "skd/a2-4223-160201"
                }
            }
        };

        //await Repository.CreateResource(resource);

        // Arrange - Prepare policy file upload
        using var client = CreateClient();
        string token = PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        string fileName = "policy.xml";
        string filePath = "Data/AppPolicies/skd/app_skd_a2-4223-160201/policy.xml";

        Uri requestUri = new Uri($"resourceregistry/api/v1/Resource/{resource.Identifier}/policy", UriKind.Relative);

        ByteArrayContent fileContent = new ByteArrayContent(File.ReadAllBytes(filePath));
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");

        MultipartFormDataContent content = new();
        content.Add(fileContent, "policyFile", fileName);

        HttpRequestMessage httpRequestMessage = new() { Method = HttpMethod.Post, RequestUri = requestUri, Content = content };
        httpRequestMessage.Headers.Add("ContentType", "multipart/form-data");

        // Act - Store the policy (this should succeed with org/app attributes)
        HttpResponseMessage response = await client.SendAsync(httpRequestMessage, CancellationToken);

        // Assert - Policy should be stored successfully
        if (response.StatusCode != HttpStatusCode.Created)
        {
            string errorContent = await response.Content.ReadAsStringAsync(CancellationToken);
            Assert.Fail($"Expected Created but got {response.StatusCode}. Error: {errorContent}");
        }
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        // Verify subjects were extracted from the policy
        requestUri = new Uri($"resourceregistry/api/v1/resource/{resource.Identifier}/policy/subjects", UriKind.Relative);

        httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, requestUri);
        httpRequestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage subjectsResponse = await client.SendAsync(httpRequestMessage, CancellationToken);
        Paginated<AttributeMatchV2>? subjectMatch = await subjectsResponse.Content.ReadFromJsonAsync<Paginated<AttributeMatchV2>>(cancellationToken: CancellationToken);

        Assert.Equal(HttpStatusCode.OK, subjectsResponse.StatusCode);
        Assert.NotNull(subjectMatch);
        Assert.True(subjectMatch.Items.Count() > 0, "Policy should contain subjects");
    }

    #region Utils
    // TTD runs as an admin, which skips the owner check, so only validation stops an invalid organization number
    private static string GetOrganizationNumberFormatToken(string orgCode)
        => orgCode == "ttd"
            ? PrincipalUtil.GetOrgToken("digdir", "991825827", "altinn:resourceregistry/resource.admin")
            : PrincipalUtil.GetOrgToken("skd", "974761076", "altinn:resourceregistry/resource.write");

    private static ServiceResource CreateOrganizationNumberFormatResource(string organization, string orgCode)
    {
        return new ServiceResource()
        {
            Identifier = "superdupertjenestene",
            Title = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
            Description = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
            RightDescription = new Dictionary<string, string> { { "en", "English" }, { "nb", "Bokmal" }, { "nn", "Nynorsk" } },
            Status = "Completed",
            ContactPoints = new List<ContactPoint>() { new ContactPoint() { Category = "Support", ContactPage = "support.skd.no", Email = "support@skd.no", Telephone = "+4790012345" } },
            HasCompetentAuthority = new Altinn.ResourceRegistry.Core.Models.CompetentAuthority()
            {
                Organization = organization,
                Orgcode = orgCode,
            },
            ResourceType = ResourceType.GenericAccessResource,
        };
    }

    private async Task AssertOrganizationNumberFormatResult(HttpResponseMessage response, HttpStatusCode expected, string identifier, string organization)
    {
        Assert.Equal(expected, response.StatusCode);

        if (response.IsSuccessStatusCode)
        {
            ServiceResource? stored = await Repository.GetResource(identifier, null);
            Assert.NotNull(stored);
            Assert.Equal(organization.Trim(), stored.HasCompetentAuthority?.Organization);
        }
        else
        {
            ValidationProblemDetails? errordetails = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(_jsonOptions);
            Assert.NotNull(errordetails);
            Assert.Contains(errordetails.Errors, e => e.Key == "HasCompetentAuthority.Organization");
        }
    }

    private static ServiceResource CreateTestResource(string identifier, string orgCode = "ttd")
    {
        return new ServiceResource
        {
            Identifier = identifier,
            HasCompetentAuthority = new CompetentAuthority
            {
                Organization = "991825827",
                Orgcode = orgCode
            }
        };
    }

    private static ResourceSubjects CreateResourceSubjects(string resourceurn, List<string> subjecturns, string owner)
    {
        AttributeMatchV2 resourceMatch = new AttributeMatchV2
        {
            Type = resourceurn.Substring(0, resourceurn.LastIndexOf(':')),
            Value = resourceurn.Substring(resourceurn.LastIndexOf(':') + 1),
            Urn = resourceurn
        };

        ResourceSubjects resourceSubjects = new ResourceSubjects
        {
            Resource = resourceMatch,
            Subjects = new List<AttributeMatchV2>(),
            ResourceOwner = owner
        };

        resourceSubjects.Subjects = new List<AttributeMatchV2>();
        foreach (string subjecturn in subjecturns)
        {
            resourceSubjects.Subjects.Add(new AttributeMatchV2
            {
                Type = subjecturn.Substring(0, subjecturn.LastIndexOf(':')),
                Value = subjecturn.Substring(subjecturn.LastIndexOf(':') + 1),
                Urn = subjecturn
            });
        }

        return resourceSubjects;
    }


    private async Task LoadTestData()
    {
        List<ServiceResource> testData = await GetTestData();
        foreach (ServiceResource resource in testData)
        {
            await Repository.CreateResource(resource);
        }
    }

    private async Task LoadTestDataWithUpdates()
    {
        List<ServiceResource> testData = await GetTestData();
        foreach (ServiceResource resource in testData)
        {
            await Repository.CreateResource(resource);
        }

        foreach (ServiceResource resource in testData)
        {
            resource.Description = new Dictionary<string, string> { { "en", "Updated English" }, { "nb", "Updated Bokmal" }, { "nn", "Updated Nynorsk" } };
            await Repository.UpdateResource(resource);
        }

        RegisterResourceRepositoryMock repositoryMock = new();
        ServiceResource? version7658 = await repositoryMock.GetResource("skd-migrert-4628-1-7846", null);
        if (version7658 != null)
        {
            await Repository.UpdateResource(version7658);
        }

        ServiceResource? version9546 = await repositoryMock.GetResource("skd-migrert-4628-1-9546", null);
        if (version9546 != null)
        {
            await Repository.UpdateResource(version9546);
        }
    }


    private async Task<List<ServiceResource>> GetTestData()
    {
        List<ServiceResource> resources = new List<ServiceResource>();

        RegisterResourceRepositoryMock repositoryMock = new RegisterResourceRepositoryMock();

        string[] testResources = GetTestServices();

        foreach (string testResource in testResources)
        {
            ServiceResource? resource = await repositoryMock.GetResource(testResource, null);
            if (resource != null)
            {
                resources.Add(resource);
            }
        }

        return resources;
    }

    private string[] GetTestServices()
    {
        return
        [
            "eformidling-dpo-meldingsutveksling",
            "korrespondanse-fra-sivilforsvaret",
            "skd-maskinportenschemaid-8",
            "ske-innrapportering-boligsameie",
            "stami-samtykke-must",
            "skd-migrert-4628-1-7381"
        ];

    }

    #endregion
}
