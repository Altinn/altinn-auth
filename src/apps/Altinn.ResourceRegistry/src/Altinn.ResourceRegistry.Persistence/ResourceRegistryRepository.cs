using System.Data;
using System.Data.SqlTypes;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Altinn.Authorization.ProblemDetails;
using Altinn.Authorization.Xacml.Constants;
using Altinn.ResourceRegistry.Core;
using Altinn.ResourceRegistry.Core.Errors;
using Altinn.ResourceRegistry.Core.Models;
using Altinn.ResourceRegistry.Persistence.Extensions;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Altinn.ResourceRegistry.Persistence;

/// <summary>
/// The repository implementation for postgre database operations on resource registry
/// </summary>
internal class ResourceRegistryRepository : IResourceRegistryRepository
{
    private static readonly JsonSerializerOptions JsonSerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver().WithAddedModifier(static typeInfo =>
        {
            if (typeInfo.Type == typeof(ServiceResource))
            {
                // Timestamps belong to the database columns, never to client-supplied metadata JSON.
                foreach (var property in typeInfo.Properties)
                {
                    if (property.AttributeProvider is PropertyInfo { Name: nameof(ServiceResource.CreatedAt) or nameof(ServiceResource.UpdatedAt) })
                    {
                        property.Get = null;
                        property.Set = null;
                    }
                }
            }
        }),
    };

    private readonly NpgsqlDataSource _conn;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResourceRegistryRepository"/> class
    /// </summary>
    /// <param name="conn">The database connection</param>
    /// <param name="logger">Logger</param>
    public ResourceRegistryRepository(
        NpgsqlDataSource conn,
        ILogger<ResourceRegistryRepository> logger)
    {
        _conn = conn;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<List<ServiceResource>> Search(
        ResourceSearch resourceSearch,
        bool includeAllVersions = false,
        CancellationToken cancellationToken = default)
    {
        string versionFilter = includeAllVersions ? string.Empty : "WHERE rn = 1";

        string query = /*strpsql*/@$"
        WITH ranked AS (
            SELECT
                ri.identifier,
                ri.created,
                res.modified,
                res.serviceresourcejson,
                res.version_id,
                ROW_NUMBER() OVER (
                    PARTITION BY ri.identifier
                    ORDER BY res.version_id DESC
                ) AS rn
            FROM resourceregistry.resources res
            JOIN resourceregistry.resource_identifier ri
                ON res.identifier = ri.identifier
            WHERE (@id IS NULL OR ri.identifier ILIKE concat('%', @id, '%'))
              AND (@title IS NULL OR serviceresourcejson ->> 'title' ILIKE concat('%', @title, '%'))
              AND (@description IS NULL OR serviceresourcejson ->> 'description' ILIKE concat('%', @description, '%'))
              AND (@resourcetype IS NULL OR serviceresourcejson ->> 'resourceType' ILIKE @resourcetype::text)
              AND (@keyword IS NULL OR serviceresourcejson ->> 'keywords' ILIKE concat('%', @keyword, '%'))
        )
        SELECT identifier, created, modified, serviceresourcejson, version_id
        FROM ranked
        {versionFilter}
        ORDER BY identifier;
        ";

        try
        {
            await using var pgcom = _conn.CreateCommand(query);
            pgcom.Parameters.AddWithNullableValue("id", NpgsqlDbType.Text, resourceSearch.Id);
            pgcom.Parameters.AddWithNullableValue("title", NpgsqlDbType.Text, resourceSearch.Title);
            pgcom.Parameters.AddWithNullableValue("description", NpgsqlDbType.Text, resourceSearch.Description);
            pgcom.Parameters.AddWithNullableValue("resourcetype", NpgsqlDbType.Text, resourceSearch.ResourceType?.ToString());
            pgcom.Parameters.AddWithNullableValue("keyword", NpgsqlDbType.Text, resourceSearch.Keyword);

            return await pgcom.ExecuteEnumerableAsync(cancellationToken)
                 .Select(GetServiceResource)
                .ToListAsync(cancellationToken);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Authorization // ResourceRegistryRepository // Search // Exception");
            throw;
        }
    }

    /// <summary>
    /// Creates a new service resource in the database
    /// </summary>
    public Task<ServiceResource> CreateResource(ServiceResource resource, CancellationToken cancellationToken = default)
        => CreateResource(resource, whenRevived: null, cancellationToken);

    /// <inheritdoc/>
    public async Task<ServiceResource> CreateResource(ServiceResource resource, Func<CancellationToken, Task>? whenRevived, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(resource.Identifier);

        var json = JsonSerializer.SerializeToDocument(resource, JsonSerializerOptions);

        await using var conn = await _conn.OpenConnectionAsync(cancellationToken);
        await using var tx = await conn.BeginTransactionAsync(cancellationToken);

        try
        {
            // A deleted resource keeps its resource_identifier row (see DeleteResource), so reuse it
            // when the identifier is created again. The policy was removed with the resource, so the
            // revived row starts without one, like a new resource, and any subjects still left from
            // the old policy (resources deleted before subjects were cleared on delete) are removed.
            long revived;
            await using (var revive = new NpgsqlCommand(
                @"
                WITH revived AS (
                    UPDATE resourceregistry.resource_identifier
                    SET deleted = false,
                        created = now(),
                        policy_uploaded = false,
                        global_change_id = resourceregistry.tx_nextval('resourceregistry.resource_change_id_seq'),
                        last_changed = now()
                    WHERE identifier = @identifier
                      AND deleted
                    RETURNING identifier
                ), subjects AS (
                    UPDATE resourceregistry.resourcesubjects
                    SET deleted = true,
                        updated_at = now()
                    WHERE resource_urn = @resource_urn
                      AND deleted = false
                      AND EXISTS (SELECT 1 FROM revived)
                )
                SELECT count(*) FROM revived;",
                conn,
                tx))
            {
                revive.Parameters.AddWithValue("identifier", NpgsqlDbType.Text, resource.Identifier);
                revive.Parameters.AddWithValue("resource_urn", NpgsqlDbType.Text, ResourceUrn(resource.Identifier));
                revived = (long)(await revive.ExecuteScalarAsync(cancellationToken))!;
            }

            // Otherwise insert a new row. For a live resource this raises the unique violation that
            // the caller reports as a conflict.
            if (revived == 0)
            {
                await using var cmd1 = new NpgsqlCommand(
                    @"
                    INSERT INTO resourceregistry.resource_identifier(identifier, created)
                    VALUES (@identifier, now());",
                    conn,
                    tx);
                cmd1.Parameters.AddWithValue("identifier", NpgsqlDbType.Text, resource.Identifier);
                await cmd1.ExecuteNonQueryAsync(cancellationToken);
            }

            ServiceResource serviceResource;

            await using (var cmd2 = new NpgsqlCommand(
                @"
                INSERT INTO resourceregistry.resources(
                    identifier,
                    created,
                    modified,
                    serviceresourcejson
                )
                VALUES (
                    @identifier,
                    now(),
                    now(),
                    @serviceresourcejson
                )
                RETURNING identifier, created, modified, serviceresourcejson, version_id;",
                conn,
                tx))
            {
                cmd2.Parameters.AddWithValue("identifier", NpgsqlDbType.Text, resource.Identifier);
                cmd2.Parameters.AddWithValue("serviceresourcejson", NpgsqlDbType.Jsonb, json);

                await using (var reader = await cmd2.ExecuteReaderAsync(cancellationToken))
                {
                    if (!await reader.ReadAsync(cancellationToken))
                    {
                        throw new SqlNullValueException("No result from database when creating resource version");
                    }

                    serviceResource = await GetServiceResource(reader, cancellationToken);
                }
            }

            // A new resource_identifier row gets its global_change_id and last_changed from the
            // column defaults (tx_nextval and now()); a revived row got them in the update above.

            // The revive update holds the lock on the identifier row until the commit, so the caller's
            // cleanup runs for exactly one create, never for a resource another create has made live.
            // It runs last, because it may not be undoable; if it throws, the resource stays deleted.
            if (revived > 0 && whenRevived is not null)
            {
                await whenRevived(cancellationToken);
            }

            await tx.CommitAsync(cancellationToken);
            return serviceResource;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw;
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Authorization // ResourceRegistryRepository // CreateResource // Exception");
            throw;
        }
    }

    /// <inheritdoc/>
    public Task<DeletedResource?> DeleteResource(string id, CancellationToken cancellationToken = default)
        => DeleteResource(id, beforeCommit: null, cancellationToken);

    /// <inheritdoc/>
    public async Task<DeletedResource?> DeleteResource(string id, Func<DateTimeOffset, CancellationToken, Task>? beforeCommit, CancellationToken cancellationToken = default)
    {
        // Deleting a resource removes all its version rows; the latest version is returned with the
        // time of the deletion. The resource_identifier row is kept and marked deleted, so the change
        // feed can exclude the resource (and expose the deletion later if needed). The subjects from
        // its policy are soft-deleted, so consumers of the updated subjects see them removed.
        //
        // The identifier row is locked until the deletion commits, after beforeCommit has run.
        // Creating the identifier again, updating the resource and flagging a policy upload all
        // wait for the lock, so none of them sees the resource before the caller's cleanup is done.
        // If the cleanup fails, the deletion is rolled back and can be retried.
        //
        // The subjects are soft-deleted last, right before the commit, and stamped with clock_timestamp()
        // rather than now(). now() is when the transaction started, which would put the tombstones behind
        // subject changes that other transactions commit while the cleanup runs. A reader paging the
        // updated subjects past those changes would then never see the tombstones.
        const string LOCK = /*strpsql*/@"
            SELECT 1
            FROM resourceregistry.resource_identifier
            WHERE identifier = @identifier
              AND NOT deleted
            FOR UPDATE";

        const string QUERY = /*strpsql*/@"
            WITH del AS (
                DELETE FROM resourceregistry.resources
                WHERE identifier = @identifier
                RETURNING identifier, created, modified, serviceresourcejson, version_id
            ), bump AS (
                UPDATE resourceregistry.resource_identifier ri
                SET deleted = true,
                    global_change_id = resourceregistry.tx_nextval('resourceregistry.resource_change_id_seq'),
                    last_changed = now()
                WHERE ri.identifier = @identifier
                  AND EXISTS (SELECT 1 FROM del)
                RETURNING ri.identifier, ri.created, ri.last_changed
            )
            SELECT del.identifier, bump.created, del.modified, del.serviceresourcejson, del.version_id, bump.last_changed AS deleted_at
            FROM del
            JOIN bump ON bump.identifier = del.identifier
            ORDER BY del.version_id DESC
            LIMIT 1
            ";

        const string DELETE_SUBJECTS = /*strpsql*/@"
            UPDATE resourceregistry.resourcesubjects
            SET deleted = true,
                updated_at = clock_timestamp()
            WHERE resource_urn = @resource_urn
              AND deleted = false";

        try
        {
            await using var conn = await _conn.OpenConnectionAsync(cancellationToken);
            await using var tx = await conn.BeginTransactionAsync(cancellationToken);

            await using (var lockCmd = new NpgsqlCommand(LOCK, conn, tx))
            {
                lockCmd.Parameters.AddWithValue("identifier", NpgsqlDbType.Text, id);
                if (await lockCmd.ExecuteScalarAsync(cancellationToken) is null)
                {
                    return null;
                }
            }

            DeletedResource? deleted;
            await using (var pgcom = new NpgsqlCommand(QUERY, conn, tx))
            {
                pgcom.Parameters.AddWithValue("identifier", NpgsqlDbType.Text, id);

                deleted = await pgcom.ExecuteEnumerableAsync(cancellationToken)
                    .Select(async (reader, ct) => new DeletedResource(
                        await GetServiceResource(reader, ct),
                        await reader.GetFieldValueAsync<DateTimeOffset>("deleted_at", ct)))
                    .SingleOrDefaultAsync(cancellationToken);
            }

            if (deleted is null)
            {
                return null;
            }

            if (beforeCommit is not null)
            {
                await beforeCommit(deleted.DeletedAt, cancellationToken);
            }

            await using (var subjectsCmd = new NpgsqlCommand(DELETE_SUBJECTS, conn, tx))
            {
                subjectsCmd.Parameters.AddWithValue("resource_urn", NpgsqlDbType.Text, ResourceUrn(id));
                await subjectsCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            await tx.CommitAsync(cancellationToken);
            return deleted;
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Authorization // ResourceRegistryRepository // DeleteResource // Exception");
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<DateTimeOffset?> GetResourceDeletedAt(string id, CancellationToken cancellationToken = default)
    {
        // last_changed is set when the resource is deleted. Nothing changes a deleted row until the
        // identifier is created again; SetResourceSubjects skips deleted rows for that reason.
        const string QUERY = /*strpsql*/@"
            SELECT last_changed
            FROM resourceregistry.resource_identifier
            WHERE identifier = @identifier
              AND deleted";

        try
        {
            await using var pgcom = _conn.CreateCommand(QUERY);
            pgcom.Parameters.AddWithValue("identifier", NpgsqlDbType.Text, id);

            return await pgcom.ExecuteScalarAsync(cancellationToken) switch
            {
                DateTime deletedAt => new DateTimeOffset(deletedAt, TimeSpan.Zero),
                DateTimeOffset deletedAt => deletedAt,
                _ => null,
            };
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Authorization // ResourceRegistryRepository // GetResourceDeletedAt // Exception");
            throw;
        }
    }

    private static string ResourceUrn(string id)
        => $"{AltinnXacmlConstants.MatchAttributeIdentifiers.ResourceRegistryAttribute}:{id}";

    /// <inheritdoc/>
    public async Task<ServiceResource?> GetResource(string id, int? versionId, CancellationToken cancellationToken = default)
    {
        string query = string.Empty;

        if (versionId != null)
        {
            query = /*strpsql*/@"
            SELECT ri.identifier, ri.created, res.modified, res.serviceresourcejson, res.version_id
            FROM resourceregistry.resources res 
            join resourceregistry.resource_identifier ri on res.identifier = ri.identifier
            WHERE res.identifier = @identifier
            AND res.version_id = @versionId";
        }
        else
        {
            // Get the latest version using the current_resources view
            query = /*strpsql*/@"
            SELECT res.identifier, ri.created, res.modified, res.serviceresourcejson, res.version_id
            FROM resourceregistry.current_resources res
            JOIN resourceregistry.resource_identifier ri ON ri.identifier = res.identifier
            WHERE res.identifier = @identifier";
        }

        try
        {
            await using var pgcom = _conn.CreateCommand(query);
            pgcom.Parameters.AddWithValue("identifier", NpgsqlDbType.Text, id);

            if (versionId.HasValue)
            {
                pgcom.Parameters.AddWithValue("versionId", NpgsqlDbType.Integer, versionId.Value);
            }

            var serviceResource = await pgcom.ExecuteEnumerableAsync(cancellationToken)
                .Select(GetServiceResource)
                .SingleOrDefaultAsync(cancellationToken);

            return serviceResource;
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Authorization // ResourceRegistryRepository // GetResource // Exception");
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<Result<CompetentAuthorityReference>> GetResourceOwner(string id, CancellationToken cancellationToken = default)
    {
        const string QUERY =
            /*strpsql*/"""
            SELECT
                serviceresourcejson->'hasCompetentAuthority'->>'organization' AS organization,
                serviceresourcejson->'hasCompetentAuthority'->>'orgcode' AS orgcode
            FROM resourceregistry.current_resources
            WHERE identifier = @identifier
            """;

        await using var cmd = _conn.CreateCommand(QUERY);
        cmd.Parameters.AddWithValue("identifier", NpgsqlDbType.Text, id);

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return Problems.ResourceReference_NotFound;
        }

        var org = reader.GetString(0);
        var orgCode = reader.GetString(1);

        var authority = new CompetentAuthorityReference
        {
            Organization = org,
            Orgcode = orgCode,
        };

        return authority;
    }

    /// <inheritdoc/>
    public async Task<ServiceResource?> UpdateResource(ServiceResource resource, CancellationToken cancellationToken = default)
    {
        // Lock the identifier row first, as DeleteResource does. An update that read the resource
        // before a deletion then waits for it, finds the identifier deleted, and writes nothing,
        // instead of adding a version row to a deleted resource and moving its deletion time.
        const string LOCK = /*strpsql*/@"
            SELECT 1
            FROM resourceregistry.resource_identifier
            WHERE identifier = @identifier
              AND NOT deleted
            FOR UPDATE";

        const string QUERY = /*strpsql*/@"
            WITH ins AS (
                INSERT INTO resourceregistry.resources(
                    identifier,
                    created,
                    modified,
                    serviceresourcejson
                )
                VALUES
                (
                    @identifier,
                    Now(),
                    Now(),
                    @serviceresourcejson
                )
                RETURNING identifier, created, modified, serviceresourcejson, version_id
            ), bump AS (
                UPDATE resourceregistry.resource_identifier ri
                SET global_change_id = resourceregistry.tx_nextval('resourceregistry.resource_change_id_seq'),
                    last_changed = ins.modified
                FROM ins
                WHERE ri.identifier = ins.identifier
            )
            SELECT ins.identifier, ri.created, ins.modified, ins.serviceresourcejson, ins.version_id
            FROM ins
            JOIN resourceregistry.resource_identifier ri ON ri.identifier = ins.identifier
            ";

        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(resource.Identifier);
        var json = JsonSerializer.SerializeToDocument(resource, JsonSerializerOptions);
        try
        {
            await using var conn = await _conn.OpenConnectionAsync(cancellationToken);
            await using var tx = await conn.BeginTransactionAsync(cancellationToken);

            await using (var lockCmd = new NpgsqlCommand(LOCK, conn, tx))
            {
                lockCmd.Parameters.AddWithValue("identifier", NpgsqlDbType.Text, resource.Identifier);
                if (await lockCmd.ExecuteScalarAsync(cancellationToken) is null)
                {
                    return null;
                }
            }

            ServiceResource? serviceResource;
            await using (var pgcom = new NpgsqlCommand(QUERY, conn, tx))
            {
                pgcom.Parameters.AddWithValue("identifier", NpgsqlDbType.Text, resource.Identifier);
                pgcom.Parameters.AddWithValue("serviceresourcejson", NpgsqlDbType.Jsonb, json);

                serviceResource = await pgcom.ExecuteEnumerableAsync(cancellationToken)
                    .Select(GetServiceResource)
                    .FirstOrDefaultAsync(cancellationToken);
            }

            await tx.CommitAsync(cancellationToken);
            return serviceResource ?? throw new SqlNullValueException("No result from database");
        }
        catch (Exception e)
        {
            if (!e.Message.Contains("duplicate key value violates unique constraint"))
            {
                _logger.LogError(e, "Authorization // ResourceRegistryRepository // GetResource // Exception");
            }

            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<List<SubjectResources>> FindResourcesForSubjects(IEnumerable<string> subjects, CancellationToken cancellationToken = default)
    {
        const string findResourcesSQL = /*strpsql*/@"select * from resourceregistry.resourcesubjects WHERE subject_urn = ANY(@subjects) AND deleted = false";

        await using NpgsqlCommand pgcom = _conn.CreateCommand(findResourcesSQL);
        pgcom.Parameters.AddWithValue("subjects", subjects.ToArray());
        await using NpgsqlDataReader reader = await pgcom.ExecuteReaderAsync(cancellationToken);

        Dictionary<string, SubjectResources> allSubjectResources = new Dictionary<string, SubjectResources>();

        while (await reader.ReadAsync(cancellationToken))
        {
            AttributeMatchV2 subjectMatch = GetSubjectAttribute(reader);
            AttributeMatchV2 resourceAttributeMatch = GetResourceAttribute(reader);

            if (allSubjectResources.TryGetValue(subjectMatch.Urn, out SubjectResources? existingSubjectResource))
            {
                existingSubjectResource.Resources.Add(resourceAttributeMatch);
            }
            else
            {
                SubjectResources subjectResources = new SubjectResources
                {
                    Subject = subjectMatch,
                    Resources = new List<AttributeMatchV2>() { resourceAttributeMatch }
                };
                allSubjectResources.Add(subjectResources.Subject.Urn, subjectResources);
            }
        }

        List<SubjectResources> subjectResourcesList = new List<SubjectResources>();

        foreach (KeyValuePair<string, SubjectResources> kvp in allSubjectResources)
        {
            subjectResourcesList.Add(kvp.Value);
        }

        return subjectResourcesList;
    }

    private static AttributeMatchV2 GetSubjectAttribute(NpgsqlDataReader reader)
    {
        return new AttributeMatchV2
        {
            Type = reader.GetFieldValue<string>("subject_type"),
            Value = reader.GetFieldValue<string>("subject_value"),
            Urn = reader.GetFieldValue<string>("subject_urn")
        };
    }

    private static AttributeMatchV2 GetResourceAttribute(NpgsqlDataReader reader)
    {
        return new AttributeMatchV2
        {
            Type = reader.GetFieldValue<string>("resource_type"),
            Value = reader.GetFieldValue<string>("resource_value"),
            Urn = reader.GetFieldValue<string>("resource_urn")
        };
    }

    /// <inheritdoc/>
    public async Task<List<ResourceSubjects>> FindSubjectsForResources(IEnumerable<string> resources, CancellationToken cancellationToken = default)
    {
        const string findResourcesSQL = /*strpsql*/@"select * from resourceregistry.resourcesubjects WHERE resource_urn = ANY(@resources) AND deleted = false";

        await using NpgsqlCommand pgcom = _conn.CreateCommand(findResourcesSQL);
        pgcom.Parameters.AddWithValue("resources", resources.ToArray());
        await using NpgsqlDataReader reader = await pgcom.ExecuteReaderAsync(cancellationToken);

        Dictionary<string, ResourceSubjects> allResourceSubjects = new Dictionary<string, ResourceSubjects>();

        while (await reader.ReadAsync(cancellationToken))
        {
            AttributeMatchV2 subjectMatch = GetSubjectAttribute(reader);
            AttributeMatchV2 resourceAttributeMatch = GetResourceAttribute(reader);

            string owner = reader.GetFieldValue<string>("resource_owner");

            if (allResourceSubjects.TryGetValue(resourceAttributeMatch.Urn, out ResourceSubjects? resourceSubjectsExt))
            {
                resourceSubjectsExt.Subjects.Add(subjectMatch);
            }
            else
            {
                ResourceSubjects resourceSubjects = new ResourceSubjects
                {
                    Resource = resourceAttributeMatch,
                    Subjects = new List<AttributeMatchV2>() { subjectMatch },
                    ResourceOwner = owner
                };
                allResourceSubjects.Add(resourceSubjects.Resource.Urn, resourceSubjects);
            }
        }

        List<ResourceSubjects> subjectResources = new List<ResourceSubjects>();

        foreach (KeyValuePair<string, ResourceSubjects> kvp in allResourceSubjects)
        {
            subjectResources.Add(kvp.Value);
        }

        return subjectResources;
    }

    /// <inheritdoc/>
    public async Task<List<UpdatedResourceSubject>> FindUpdatedResourceSubjects(DateTimeOffset lastUpdated, int limit, (Uri ResourceUrn, Uri SubjectUrn)? skipPast = null, CancellationToken cancellationToken = default)
    {
        const string selectUpdatedPairs = /*strpsql*/
            """
            SELECT resource_urn, subject_urn, updated_at, deleted
            FROM resourceregistry.resourcesubjects 
            WHERE (updated_at, resource_urn, subject_urn) > (@updated_at, @resource_urn, @subject_urn) 
            ORDER BY updated_at, resource_urn, subject_urn LIMIT @limit
            """;

        await using NpgsqlConnection conn = await _conn.OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand selectCmd = new NpgsqlCommand(selectUpdatedPairs, conn);
        selectCmd.Parameters.AddWithValue("updated_at", NpgsqlDbType.TimestampTz, lastUpdated);
        selectCmd.Parameters.AddWithValue("resource_urn", NpgsqlDbType.Text, skipPast?.ResourceUrn.ToString() ?? string.Empty);
        selectCmd.Parameters.AddWithValue("subject_urn", NpgsqlDbType.Text, skipPast?.SubjectUrn.ToString() ?? string.Empty);
        selectCmd.Parameters.AddWithValue("limit", NpgsqlDbType.Integer, limit);
        await selectCmd.PrepareAsync(cancellationToken);
        await using NpgsqlDataReader reader = await selectCmd.ExecuteReaderAsync(cancellationToken);

        List<UpdatedResourceSubject> updatedResourceSubjects = new List<UpdatedResourceSubject>();

        while (await reader.ReadAsync(cancellationToken))
        {
            updatedResourceSubjects.Add(new UpdatedResourceSubject
            {
                ResourceUrn = new Uri(await reader.GetFieldValueAsync<string>("resource_urn", cancellationToken: cancellationToken)),
                SubjectUrn = new Uri(await reader.GetFieldValueAsync<string>("subject_urn", cancellationToken: cancellationToken)),
                UpdatedAt = await reader.GetFieldValueAsync<DateTimeOffset>("updated_at", cancellationToken: cancellationToken),
                Deleted = await reader.GetFieldValueAsync<bool>("deleted", cancellationToken: cancellationToken)
            });
        }

        return updatedResourceSubjects;
    }

    /// <inheritdoc/>
    public async Task<List<ResourceChange>> FindChangedResources(long skipPastChangeId, int limit, CancellationToken cancellationToken = default)
    {
        // Deleted resources and resources that have never had a policy uploaded are excluded from
        // the feed. A policy may be empty on purpose, so "has a policy" is the policy_uploaded
        // flag, not the presence of resource subjects. The scan is capped at tx_max_safeval so a
        // change id drawn by a still-running transaction can never be paged past and lost; see
        // Migration/v0.10-resource-change-feed/01-functions.sql.
        const string selectChangedResources = /*strpsql*/
            """
            SELECT identifier, global_change_id, last_changed
            FROM resourceregistry.resource_identifier
            WHERE global_change_id > @change_id
              AND global_change_id <= resourceregistry.tx_max_safeval('resourceregistry.resource_change_id_seq')
              AND policy_uploaded = true
              AND deleted = false
            ORDER BY global_change_id
            LIMIT @limit
            """;

        await using NpgsqlConnection conn = await _conn.OpenConnectionAsync(cancellationToken);
        await using NpgsqlCommand selectCmd = new NpgsqlCommand(selectChangedResources, conn);
        selectCmd.Parameters.AddWithValue("change_id", NpgsqlDbType.Bigint, skipPastChangeId);
        selectCmd.Parameters.AddWithValue("limit", NpgsqlDbType.Integer, limit);
        await selectCmd.PrepareAsync(cancellationToken);
        await using NpgsqlDataReader reader = await selectCmd.ExecuteReaderAsync(cancellationToken);

        List<ResourceChange> changedResources = new List<ResourceChange>();

        while (await reader.ReadAsync(cancellationToken))
        {
            changedResources.Add(new ResourceChange
            {
                ResourceId = await reader.GetFieldValueAsync<string>("identifier", cancellationToken: cancellationToken),
                ChangeId = await reader.GetFieldValueAsync<long>("global_change_id", cancellationToken: cancellationToken),
                ChangedAt = await reader.GetFieldValueAsync<DateTimeOffset>("last_changed", cancellationToken: cancellationToken)
            });
        }

        return changedResources;
    }

    /// <inheritdoc/>
    public async Task SetResourceSubjects(ResourceSubjects resourceSubjects, bool logPolicyChange = false, CancellationToken cancellationToken = default)
    {
        const string selectExistingPairsSQL = "SELECT subject_urn FROM resourceregistry.resourcesubjects WHERE resource_urn = @resourceurn AND deleted = false";
        const string softDeletePairSQL = "UPDATE resourceregistry.resourcesubjects SET deleted = true, updated_at = NOW() WHERE resource_urn = @resourceurn AND subject_urn = ANY(@subjecturns)";
        const string insertOrUpdatePairsSQL = /*strpsql*/
        """
        INSERT INTO resourceregistry.resourcesubjects (
            resource_type, resource_value, resource_urn, subject_type, subject_value, subject_urn, resource_owner, deleted
        )
        SELECT 
            @resourcetype AS resource_type, 
            @resourcevalue AS resource_value,
            @resourceurn AS resource_urn,
            unnest(@subjecttype) AS subject_type,
            unnest(@subjectvalue) AS subject_value,
            unnest(@subjecturn) AS subject_urn,
            @owner AS resource_owner,
            false AS deleted
        ON CONFLICT (resource_urn, subject_urn) DO UPDATE SET deleted = false, updated_at = NOW()
        """;

        await using NpgsqlConnection conn = await _conn.OpenConnectionAsync(cancellationToken);
        await using NpgsqlTransaction tx = await conn.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        // Step 1: Retrieve existing subjects for this Resource from the database
        var existingSubjects = new List<string>();

        await using (var selectCmd = new NpgsqlCommand(selectExistingPairsSQL, conn, tx))
        {
            selectCmd.Parameters.AddWithValue("resourceurn", resourceSubjects.Resource.Urn);

            await selectCmd.PrepareAsync(cancellationToken);
            await using (var reader = await selectCmd.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    existingSubjects.Add(reader.GetString(0));
                }
            }
        }

        // Step 2: Mark subjects as deleted if they are no longer in resourceSubjects
        var subjectUrnsToDelete = existingSubjects
            .Where(x => resourceSubjects.Subjects.TrueForAll(s => s.Urn != x))
            .ToArray();

        if (subjectUrnsToDelete.Length > 0)
        {
            await using (var updateCmd = new NpgsqlCommand(softDeletePairSQL, conn, tx))
            {
                updateCmd.Parameters.AddWithValue("resourceurn", resourceSubjects.Resource.Urn);
                updateCmd.Parameters.AddWithValue("subjecturns", NpgsqlDbType.Array | NpgsqlDbType.Text, subjectUrnsToDelete);

                await updateCmd.PrepareAsync(cancellationToken);
                await updateCmd.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        // Step 3: Insert new resource-subject pairs, or set deleted=false on any previously deleted pairs now re-enabled.
        var newSubjects = resourceSubjects.Subjects.Where(s => !existingSubjects.Contains(s.Urn)).ToArray();

        var subjectTypes = newSubjects.Select(s => s.Type).ToArray();
        var subjectValues = newSubjects.Select(s => s.Value).ToArray();
        var subjectUrns = newSubjects.Select(s => s.Urn).ToArray();

        await using (var resourceCmd = new NpgsqlCommand(insertOrUpdatePairsSQL, conn, tx))
        {
            resourceCmd.Parameters.AddWithValue("resourcetype", NpgsqlDbType.Text, resourceSubjects.Resource.Type);
            resourceCmd.Parameters.AddWithValue("resourcevalue", NpgsqlDbType.Text, resourceSubjects.Resource.Value);
            resourceCmd.Parameters.AddWithValue("resourceurn", NpgsqlDbType.Text, resourceSubjects.Resource.Urn);
            resourceCmd.Parameters.AddWithValue("owner", NpgsqlDbType.Text, resourceSubjects.ResourceOwner);
            resourceCmd.Parameters.AddWithValue("subjecttype", NpgsqlDbType.Array | NpgsqlDbType.Text, subjectTypes);
            resourceCmd.Parameters.AddWithValue("subjectvalue", NpgsqlDbType.Array | NpgsqlDbType.Text, subjectValues);
            resourceCmd.Parameters.AddWithValue("subjecturn", NpgsqlDbType.Array | NpgsqlDbType.Text, subjectUrns);

            await resourceCmd.PrepareAsync(cancellationToken);
            await resourceCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        // Step 4: Mark the resource as having a policy and bump its global change id, in the same
        // transaction as the subject changes so the feed can never miss a committed policy update.
        // No-op for identifiers not in the registry (e.g. apps not imported as resources), and for
        // deleted resources: an upload that finishes after the deletion must not move last_changed,
        // which GetResourceDeletedAt reads as the deletion time, or flag a policy that was removed.
        if (logPolicyChange)
        {
            const string flagPolicyUploadedSQL = /*strpsql*/
                """
                UPDATE resourceregistry.resource_identifier
                SET policy_uploaded = true,
                    global_change_id = resourceregistry.tx_nextval('resourceregistry.resource_change_id_seq'),
                    last_changed = now()
                WHERE identifier = @identifier
                  AND NOT deleted
                """;

            await using (var flagCmd = new NpgsqlCommand(flagPolicyUploadedSQL, conn, tx))
            {
                flagCmd.Parameters.AddWithValue("identifier", NpgsqlDbType.Text, resourceSubjects.Resource.Value);

                await flagCmd.PrepareAsync(cancellationToken);
                await flagCmd.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await tx.CommitAsync(cancellationToken);
    }

    private static async ValueTask<ServiceResource> GetServiceResource(NpgsqlDataReader reader, CancellationToken cancellationToken = default)
    {
        var json = await reader.GetFieldValueAsync<JsonDocument>("serviceresourcejson", cancellationToken);
        int versionId = await reader.GetFieldValueAsync<int>("version_id", cancellationToken);

        ServiceResource resource = json.Deserialize<ServiceResource>(JsonSerializerOptions) ??
            throw new SqlNullValueException("Got null when trying to parse ServiceResource");

        resource.VersionId = versionId;
        resource.CreatedAt = await reader.GetFieldValueAsync<DateTimeOffset>("created", cancellationToken);
        resource.UpdatedAt = await reader.IsDBNullAsync(reader.GetOrdinal("modified"), cancellationToken)
            ? null
            : await reader.GetFieldValueAsync<DateTimeOffset>("modified", cancellationToken);
        return resource;
    }
}
