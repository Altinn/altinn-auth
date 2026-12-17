using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Dapper;
using Npgsql;

namespace Altinn.AccessMgmt.FFB.Jobs;

/// <summary>
/// Reads what the register verification compares, from Access Management and Register, and
/// writes its results to <c>dbo.registerverifystatus</c> and <c>dbo.registerverifyfinding</c>.
/// </summary>
public static class RegisterVerifyData
{
    /// <summary>
    /// The session temp table <see cref="CreateHistoryLookupAsync"/> builds.
    /// </summary>
    public const string HistoryLookup = "pg_temp.rv_assignment_history";

    /// <summary>
    /// The roles Register can assign, keyed by the Register identifier (which is the role code
    /// in Access Management). Identifiers with no matching role constant are left out.
    /// </summary>
    public static async Task<IReadOnlyDictionary<string, ConstantDefinition<Role>>> LoadRegisterRolesAsync(NpgsqlConnection reg, CancellationToken ct)
    {
        var identifiers = await reg.QueryAsync<string>(new CommandDefinition(
            "SELECT DISTINCT identifier FROM register.external_role_definition;",
            cancellationToken: ct));

        var roles = new Dictionary<string, ConstantDefinition<Role>>(StringComparer.Ordinal);
        foreach (var identifier in identifiers)
        {
            if (RoleConstants.TryGetByCode(identifier, out var role))
            {
                roles[identifier] = role;
            }
        }

        return roles;
    }

    /// <summary>
    /// Makes every later transaction on the connection read-only, so PostgreSQL itself rejects
    /// any write to a permanent table through it. Throws if the setting did not take.
    /// Temp tables are still writable, so build those first.
    /// </summary>
    public static async Task MakeReadOnlyAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        var readOnly = await connection.ExecuteScalarAsync<string>(new CommandDefinition(
            """
            SET SESSION CHARACTERISTICS AS TRANSACTION READ ONLY;
            SELECT current_setting('default_transaction_read_only');
            """,
            cancellationToken: ct));

        if (readOnly != "on")
        {
            throw new InvalidOperationException("Could not make the database session read-only.");
        }
    }

    /// <summary>
    /// Copies the assignment history of the given roles into a session temp table indexed on
    /// <c>fromid</c>. <c>dbo_history.auditassignment</c> has no such index, so a run over many
    /// organizations reads it once instead of once per batch.
    /// </summary>
    public static async Task CreateHistoryLookupAsync(NpgsqlConnection acc, Guid[] roleIds, CancellationToken ct)
    {
        await acc.ExecuteAsync(new CommandDefinition(
            """
            DROP TABLE IF EXISTS pg_temp.rv_assignment_history;
            CREATE TEMP TABLE rv_assignment_history AS
            SELECT * FROM dbo_history.auditassignment WHERE roleid = ANY(@roleIds);
            CREATE INDEX ON pg_temp.rv_assignment_history (fromid);
            ANALYZE pg_temp.rv_assignment_history;
            """,
            new { roleIds },
            commandTimeout: 0,
            cancellationToken: ct));
    }

    /// <summary>
    /// Loads the assignment history, the Register events and the involved entities for a batch
    /// of organizations. <paramref name="historyTable"/> is where to read assignment history
    /// from: <see cref="HistoryLookup"/> when it was built on <paramref name="acc"/>, or null for
    /// <c>dbo_history.auditassignment</c> (a full scan, fine for a single organization).
    /// </summary>
    public static async Task<VerifyBatchData> LoadAsync(
        NpgsqlConnection acc,
        NpgsqlConnection reg,
        IReadOnlyCollection<Guid> orgIds,
        IReadOnlyDictionary<string, ConstantDefinition<Role>> registerRoles,
        string? historyTable,
        CancellationToken ct)
    {
        var orgs = orgIds.ToArray();
        var roleIds = registerRoles.Values.Select(r => r.Id).Distinct().ToArray();
        var identifiers = registerRoles.Keys.ToArray();

        var chain = VersionChainSql.Build(
            "assignment",
            "id, fromid, toid, roleid",
            string.Empty,
            "WHERE fromid = ANY(@orgs) AND roleid = ANY(@roleIds)",
            historyTable);

        var accessRows = await acc.QueryAsync<(Guid AssignmentId, Guid FromId, Guid ToId, Guid RoleId, bool Added, DateTime At, Guid? BySystem)>(new CommandDefinition(
            $"""
            {chain}
            SELECT c.id, c.fromid, c.toid, c.roleid, true, c.audit_validfrom, c.audit_changedbysystem
            FROM chain c WHERE c.verno = 1
            UNION ALL
            SELECT c.id, c.fromid, c.toid, c.roleid, false, c.audit_validto, c.audit_deletedbysystem
            FROM chain c WHERE c.verno = c.vercount AND NOT c.is_live;
            """,
            new { orgs, roleIds },
            commandTimeout: 0,
            cancellationToken: ct));

        var accessEvents = accessRows
            .Select(r => new AmRoleEvent(r.AssignmentId, r.FromId, r.ToId, r.RoleId, r.Added, new DateTimeOffset(DateTime.SpecifyKind(r.At, DateTimeKind.Utc)), r.BySystem))
            .ToList();

        var regRows = await reg.QueryAsync<(long Id, Guid FromId, Guid ToId, string Identifier, bool Added, Guid CmdId)>(new CommandDefinition(
            """
            SELECT id, from_party, to_party, identifier, type::text = 'added', cmd_id
            FROM register.external_role_assignment_event
            WHERE from_party = ANY(@orgs) AND identifier = ANY(@identifiers)
            ORDER BY id;
            """,
            new { orgs, identifiers },
            commandTimeout: 0,
            cancellationToken: ct));

        var registerEvents = regRows
            .Select(r => new RegisterRoleEvent(r.Id, r.FromId, r.ToId, r.Identifier, r.Added, r.CmdId))
            .ToList();

        var entityIds = orgs
            .Concat(accessEvents.Select(e => e.ToId))
            .Concat(registerEvents.Select(e => e.ToId))
            .Distinct()
            .ToArray();

        var entities = await LoadEntitiesAsync(acc, entityIds, ct);

        return new VerifyBatchData(accessEvents, registerEvents, entities);
    }

    /// <summary>
    /// Loads name, organization number and date of birth for the given entities.
    /// </summary>
    public static async Task<IReadOnlyDictionary<Guid, VerifyEntity>> LoadEntitiesAsync(NpgsqlConnection acc, Guid[] ids, CancellationToken ct)
    {
        var rows = await acc.QueryAsync<(Guid Id, string? Name, string? OrgNo, DateTime? DateOfBirth)>(new CommandDefinition(
            """
            SELECT id, name, organizationidentifier, dateofbirth::timestamp
            FROM dbo.entity
            WHERE id = ANY(@ids);
            """,
            new { ids },
            commandTimeout: 0,
            cancellationToken: ct));

        return rows.ToDictionary(
            r => r.Id,
            r => new VerifyEntity(r.Id, r.Name, r.OrgNo, r.DateOfBirth is { } d ? DateOnly.FromDateTime(d) : null));
    }

    /// <summary>
    /// Writes the result for one organization: upserts its status row, keeping the columns of
    /// a check that did not run and the manual verification, and inserts findings that are not
    /// registered yet. Returns the number of new findings. These two statements are the only
    /// writes the register verification makes outside its temp table; the connections it reads
    /// through are read-only.
    /// </summary>
    public static async Task<int> SaveAsync(
        NpgsqlConnection acc,
        VerifyOrg org,
        RegisterCheckResult? register,
        BrregCheckResult? brreg,
        CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;

        await acc.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO dbo.registerverifystatus AS s
                (entityid, orgno, checkedat, registerok, registercheckedat, registerdetails, brregok, brregcheckedat, brregdetails, manuallyverified)
            VALUES (@entityId, @orgNo, @now, @registerOk, @registerCheckedAt, @registerDetails, @brregOk, @brregCheckedAt, @brregDetails, false)
            ON CONFLICT (entityid) DO UPDATE SET
                orgno = EXCLUDED.orgno,
                checkedat = EXCLUDED.checkedat,
                registerok = CASE WHEN EXCLUDED.registercheckedat IS NULL THEN s.registerok ELSE EXCLUDED.registerok END,
                registerdetails = CASE WHEN EXCLUDED.registercheckedat IS NULL THEN s.registerdetails ELSE EXCLUDED.registerdetails END,
                registercheckedat = COALESCE(EXCLUDED.registercheckedat, s.registercheckedat),
                brregok = CASE WHEN EXCLUDED.brregcheckedat IS NULL THEN s.brregok ELSE EXCLUDED.brregok END,
                brregdetails = CASE WHEN EXCLUDED.brregcheckedat IS NULL THEN s.brregdetails ELSE EXCLUDED.brregdetails END,
                brregcheckedat = COALESCE(EXCLUDED.brregcheckedat, s.brregcheckedat);
            """,
            new
            {
                entityId = org.Id,
                orgNo = org.OrgNo,
                now,
                registerOk = register?.Ok,
                registerCheckedAt = register is null ? (DateTimeOffset?)null : now,
                registerDetails = register?.Details,
                brregOk = brreg?.Ok,
                brregCheckedAt = brreg is null ? (DateTimeOffset?)null : now,
                brregDetails = brreg?.Details,
            },
            cancellationToken: ct));

        var findings = register?.Findings ?? [];
        if (findings.Count == 0)
        {
            return 0;
        }

        return await acc.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO dbo.registerverifyfinding (id, entityid, orgno, type, key, details, registeredat)
            VALUES (@Id, @EntityId, @OrgNo, @Type, @Key, @Details, @RegisteredAt)
            ON CONFLICT (entityid, type, key) DO NOTHING;
            """,
            findings.Select(f => new
            {
                Id = Guid.CreateVersion7(),
                EntityId = org.Id,
                org.OrgNo,
                f.Type,
                f.Key,
                f.Details,
                RegisteredAt = now,
            }),
            cancellationToken: ct));
    }
}
