using Altinn.Authorization.ProblemDetails;
using Altinn.ResourceRegistry.Core;
using Altinn.ResourceRegistry.Core.Errors;
using Altinn.ResourceRegistry.Core.Extensions;
using Altinn.ResourceRegistry.Core.Models;

namespace Altinn.ResourceRegistry.Tests.Mocks
{
    public class RegisterResourceRepositoryMock : IResourceRegistryRepository
    {
        public async Task<ServiceResource> CreateResource(ServiceResource resource, CancellationToken cancellationToken = default)
        {
            return await Task.FromResult<ServiceResource>(resource);
        }

        public Task<ServiceResource> CreateResource(ServiceResource resource, Func<CancellationToken, Task>? whenRevived, CancellationToken cancellationToken = default)
        {
            // The mock has no deleted resources, so nothing is revived.
            return CreateResource(resource, cancellationToken);
        }

        public async Task<ServiceResource> UpdateResource(ServiceResource resource, CancellationToken cancellationToken = default)
        {
            return await Task.FromResult<ServiceResource>(resource);
        }

        public Task<DeletedResource?> DeleteResource(string id, CancellationToken cancellationToken = default)
        {
            return DeleteResource(id, null, cancellationToken);
        }

        public async Task<DeletedResource?> DeleteResource(string id, Func<DateTimeOffset, CancellationToken, Task>? beforeCommit, CancellationToken cancellationToken = default)
        {
            ServiceResource? resource = await GetResource(id, null, cancellationToken);
            if (resource is null)
            {
                return null;
            }

            DeletedResource deleted = new(resource, DateTimeOffset.UtcNow);
            if (beforeCommit is not null)
            {
                await beforeCommit(deleted.DeletedAt, cancellationToken);
            }

            return deleted;
        }

        public Task<DateTimeOffset?> GetResourceDeletedAt(string id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<DateTimeOffset?>(null);
        }

        public async Task<ServiceResource?> GetResource(string id, int? versionID, CancellationToken cancellationToken = default)
        {
            string? resourcePath = GetResourcePath(id);
            resourcePath.AsFilePath(true);
            if (File.Exists(resourcePath))
            {
                string content = await System.IO.File.ReadAllTextAsync(resourcePath, cancellationToken);
                ServiceResource? resource = System.Text.Json.JsonSerializer.Deserialize<ServiceResource>(content, new System.Text.Json.JsonSerializerOptions() { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase }) as ServiceResource;

                return resource;
            }

            return null;
        }

        public async Task<Result<CompetentAuthorityReference>> GetResourceOwner(string id, CancellationToken cancellationToken = default)
        {
            var resource = await GetResource(id, null, cancellationToken);
            if (resource is null)
            {
                return Problems.ResourceReference_NotFound;
            }

            return resource.HasCompetentAuthority!;
        }

        public async Task<List<ServiceResource>> Search(ResourceSearch resourceSearch, bool includeAllVersions, CancellationToken cancellationToken = default)
        {
            List<ServiceResource> resources = new List<ServiceResource>();
            string? resourcePath = GetResourcePath();
            resourcePath.AsFilePath(true);
            if (resourcePath != null)
            {
                string[] files = Directory.GetFiles(resourcePath);
                if (files != null)
                {
                    foreach (string file in files)
                    {
                        string content = await System.IO.File.ReadAllTextAsync(file, cancellationToken);
                        ServiceResource? resource = System.Text.Json.JsonSerializer.Deserialize<ServiceResource>(content, new System.Text.Json.JsonSerializerOptions() { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase }) as ServiceResource;
                        if (resource != null)
                        {
                            resources.Add(resource);
                        }
                    }
                }
            }

            return resources;
        }

        private static string? GetResourcePath(string id)
        {
            string? resourcePath = GetResourcePath();
            if (resourcePath != null)
            {
                return Path.Combine(resourcePath, id + ".json");
            }

            return null;
        }

        private static string? GetResourcePath()
        {
            string? unitTestFolder = Path.GetDirectoryName(new Uri(typeof(RegisterResourceRepositoryMock).Assembly.Location).LocalPath);
            if (unitTestFolder != null)
            {
                return Path.Combine(unitTestFolder, "..", "..", "..", "Data", "Resources");
            }

            return null;
        }

        public Task<List<SubjectResources>> FindResourcesForSubjects(IEnumerable<string> subjects, CancellationToken cancellationToken = default)
        {
            List<SubjectResources> resources = new List<SubjectResources>();
            resources.Add(GetSubjectResource("urn:altinn:rolecode:utinn", new List<string> { "urn:altinn:resource:skd_mva", "urn:altinn:resource:skd_ax" }));
            return Task.FromResult(resources);
        }

        /// <inheritdoc/>
        public Task<List<ResourceSubjects>> FindSubjectsForResources(IEnumerable<string> resources, CancellationToken cancellationToken = default)
        {
            List<ResourceSubjects> resourceSubjects = new List<ResourceSubjects>();
            resourceSubjects.Add(GetResourceSubjects("urn:altinn:resource:skd_mva", new List<string> { "urn:altinn:rolecode:utinn", "urn:altinn:rolecode:dagl" }, "urn:altinn:org:skd"));
            return Task.FromResult(resourceSubjects);
        }

        public Task<List<UpdatedResourceSubject>> FindUpdatedResourceSubjects(DateTimeOffset lastUpdated, int limit, (Uri ResourceUrn, Uri SubjectUrn)? skipPast = null, CancellationToken cancellationToken = default)
        {
            List<UpdatedResourceSubject> updatedResourceSubjects = new List<UpdatedResourceSubject>();
            updatedResourceSubjects.Add(new UpdatedResourceSubject
            {
                ResourceUrn = new Uri("urn:altinn:resource:first"),
                SubjectUrn = new Uri("urn:altinn:rolecode:foobar"),
                UpdatedAt = DateTimeOffset.Parse("2024-01-01T00:00:00Z"),
                Deleted = false
            });
            updatedResourceSubjects.Add(new UpdatedResourceSubject
            {
                ResourceUrn = new Uri("urn:altinn:resource:second"),
                SubjectUrn = new Uri("urn:altinn:rolecode:foobar"),
                UpdatedAt = DateTimeOffset.Parse("2024-02-01T00:00:00Z"),
                Deleted = false
            });
            updatedResourceSubjects.Add(new UpdatedResourceSubject
            {
                ResourceUrn = new Uri("urn:altinn:resource:third"),
                SubjectUrn = new Uri("urn:altinn:rolecode:foobar"),
                UpdatedAt = DateTimeOffset.Parse("2024-03-01T00:00:00Z"),
                Deleted = false
            });

            return Task.FromResult(updatedResourceSubjects);
        }


        private static SubjectResources GetSubjectResource(string subjectUrn, List<string> resources)
        {
            AttributeMatchV2 subjectMatch = new AttributeMatchV2
            {
                Type = subjectUrn.Substring(0, subjectUrn.LastIndexOf(':')),
                Value = subjectUrn.Substring(subjectUrn.LastIndexOf(':') + 1),
                Urn = subjectUrn
            };

            SubjectResources subjectResources = new SubjectResources
            {
                Subject = subjectMatch,
                Resources = new List<AttributeMatchV2>()
            };


            subjectResources.Resources = new List<AttributeMatchV2>();
            foreach (string resource in resources)
            {
                subjectResources.Resources.Add(
                    new AttributeMatchV2
                    {
                        Type = resource.Substring(0, resource.LastIndexOf(':')),
                        Value = resource.Substring(resource.LastIndexOf(':') + 1),
                        Urn = resource
                    });

            }
            return subjectResources;
        }

        private static ResourceSubjects GetResourceSubjects(string resourceUrn, List<string> subjects, string owner)
        {
            AttributeMatchV2 resourceMatch = new AttributeMatchV2
            {
                Type = resourceUrn.Substring(0, resourceUrn.LastIndexOf(':')),
                Value = resourceUrn.Substring(resourceUrn.LastIndexOf(':') + 1),
                Urn = resourceUrn
            };

            List<AttributeMatchV2> subjectMatches = new List<AttributeMatchV2>();

            foreach (string subject in subjects)
            {
                subjectMatches.Add(new AttributeMatchV2
                {
                    Type = subject.Substring(0, subject.LastIndexOf(':')),
                    Value = subject.Substring(subject.LastIndexOf(':') + 1),
                    Urn = subject
                });
            }

            return new ResourceSubjects
            {
                Resource = resourceMatch,
                Subjects = subjectMatches,
                ResourceOwner = owner
            };
        }

        public Task SetResourceSubjects(ResourceSubjects resourceSubjects, bool logPolicyChange = false, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task<List<ResourceChange>> FindChangedResources(long skipPastChangeId, int limit, CancellationToken cancellationToken = default)
        {
            List<ResourceChange> changes = new List<ResourceChange>
            {
                new ResourceChange { ResourceId = "first", ChangedAt = DateTimeOffset.Parse("2024-01-01T00:00:00Z"), ChangeId = 1 },
                new ResourceChange { ResourceId = "second", ChangedAt = DateTimeOffset.Parse("2024-02-01T00:00:00Z"), ChangeId = 2 },
                new ResourceChange { ResourceId = "third", ChangedAt = DateTimeOffset.Parse("2024-03-01T00:00:00Z"), ChangeId = 3 },
            };

            return Task.FromResult(changes.Where(c => c.ChangeId > skipPastChangeId).Take(limit).ToList());
        }

    }
}
