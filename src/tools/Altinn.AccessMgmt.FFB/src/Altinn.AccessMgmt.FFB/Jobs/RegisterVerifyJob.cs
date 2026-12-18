using System.Diagnostics;
using Altinn.AccessMgmt.FFB.Jobs.Models;
using Altinn.AccessMgmt.FFB.Services;
using Dapper;
using Npgsql;

namespace Altinn.AccessMgmt.FFB.Jobs;

/// <summary>
/// Options for one register verification run.
/// </summary>
/// <param name="CheckRegister">Compare the assignment history with Register, and look for suspicious behaviour.</param>
/// <param name="CheckBrreg">Compare the current assignments with Enhetsregisteret: one HTTP call per organization.</param>
/// <param name="BatchSize">Organizations per batch.</param>
/// <param name="DelayMs">Pause between Enhetsregisteret calls, or between batches when only Register is checked.</param>
/// <param name="MaxBatches">Budget of batches; 0 = run until done.</param>
/// <param name="SkipCheckedWithinDays">Skip organizations whose selected checks all ran within this many days; 0 = check all.</param>
public record RegisterVerifyOptions(
    bool CheckRegister = true,
    bool CheckBrreg = false,
    int BatchSize = 500,
    int DelayMs = 200,
    int MaxBatches = 0,
    int SkipCheckedWithinDays = 0);

/// <summary>
/// Verifies the role assignments of every organization in Access Management, a batch of
/// organizations at a time in id order, and writes one status row per organization and the new
/// findings. Read-only towards the assignment data itself.
/// </summary>
/// <remarks>
/// Resuming is done through the status table: with <see cref="RegisterVerifyOptions.SkipCheckedWithinDays"/>
/// a new run skips what a stopped run already checked. The assignment history is copied once per
/// run into an indexed temp table, so an assignment deleted while the run is going can show up as
/// a mismatch; checking that organization again settles it.
/// </remarks>
public static class RegisterVerifyJob
{
    public const string JobName = "RegisterVerify";

    public static async Task RunAsync(DuoRepo repo, BrregClient brregClient, JobRun run, RegisterVerifyOptions opts, CancellationToken ct)
    {
        if (!opts.CheckRegister && !opts.CheckBrreg)
        {
            run.AddLog("Choose at least one check: Register or Enhetsregisteret.", isError: true);
            return;
        }

        var batchSize = Math.Clamp(opts.BatchSize, 10, 10_000);
        var budget = opts.MaxBatches <= 0 ? int.MaxValue : opts.MaxBatches;
        DateTimeOffset? skipSince = opts.SkipCheckedWithinDays > 0 ? DateTimeOffset.UtcNow.AddDays(-opts.SkipCheckedWithinDays) : null;

        run.AddLog($"Register verification — checks: {(opts.CheckRegister ? "Register " : string.Empty)}{(opts.CheckBrreg ? "Enhetsregisteret" : string.Empty)}; "
            + $"batch size {batchSize}, delay {opts.DelayMs} ms, batch budget {(opts.MaxBatches <= 0 ? "unlimited" : opts.MaxBatches.ToString())}"
            + (skipSince is null ? "." : $", skipping organizations checked after {skipSince:u}."));

        // Reads go through acc and reg, which are read-only: PostgreSQL rejects any write to a
        // permanent table through them. acc is made read-only once its temp table is built.
        // They are unpooled, so the read-only setting ends with them. writer is used for the
        // status and finding rows only.
        await using var acc = repo.CreateUnpooledAccConnection();
        await using var reg = repo.CreateUnpooledRegConnection();
        await using var writer = repo.CreateAccConnection();
        await acc.OpenAsync(ct);
        await reg.OpenAsync(ct);
        await writer.OpenAsync(ct);
        await RegisterVerifyData.MakeReadOnlyAsync(reg, ct);

        var roles = await RegisterVerifyData.LoadRegisterRolesAsync(reg, ct);
        run.AddLog($"{roles.Count} Register role identifiers map to Access Management roles.");

        var sw = Stopwatch.StartNew();
        await RegisterVerifyData.CreateHistoryLookupAsync(acc, roles.Values.Select(r => r.Id).Distinct().ToArray(), ct);
        run.AddLog($"Assignment history copied to {RegisterVerifyData.HistoryLookup} in {sw.Elapsed:hh\\:mm\\:ss}.");

        await RegisterVerifyData.MakeReadOnlyAsync(acc, ct);
        run.AddLog("Read connections are read-only; writes go to dbo.registerverifystatus and dbo.registerverifyfinding only.");

        var after = Guid.Empty;
        var batches = 0;
        long orgsChecked = 0, registerFailed = 0, brregFailed = 0, brregUnknown = 0, newFindings = 0;

        while (batches < budget)
        {
            ct.ThrowIfCancellationRequested();

            var orgs = await NextOrgsAsync(acc, after, batchSize, skipSince, opts, ct);
            if (orgs.Count == 0)
            {
                break;
            }

            after = orgs[^1].Id;
            batches++;
            sw.Restart();

            var data = await RegisterVerifyData.LoadAsync(acc, reg, orgs.Select(o => o.Id).ToList(), roles, RegisterVerifyData.HistoryLookup, ct);
            var accessByOrg = data.AmEvents.ToLookup(e => e.FromId);
            var registerByOrg = data.RegisterEvents.ToLookup(e => e.FromId);

            foreach (var org in orgs)
            {
                ct.ThrowIfCancellationRequested();

                var events = accessByOrg[org.Id].ToList();

                RegisterCheckResult? register = null;
                if (opts.CheckRegister)
                {
                    register = RegisterVerifyCheck.EvaluateRegister(org, events, registerByOrg[org.Id].ToList(), roles, data.Entities);
                    registerFailed += register.Ok ? 0 : 1;
                }

                BrregCheckResult? brreg = null;
                if (opts.CheckBrreg)
                {
                    brreg = await CheckBrregAsync(brregClient, run, org, events, data.Entities, ct);
                    brregFailed += brreg?.Ok == false ? 1 : 0;
                    brregUnknown += brreg is { Ok: null } ? 1 : 0;

                    if (opts.DelayMs > 0)
                    {
                        await Task.Delay(opts.DelayMs, ct);
                    }
                }

                if (register is null && brreg is null)
                {
                    continue;
                }

                newFindings += await RegisterVerifyData.SaveAsync(writer, org, register, brreg, ct);
                orgsChecked++;
            }

            run.AddLog($"Batch {batches}: {orgs.Count} organizations in {sw.Elapsed:mm\\:ss} (last {orgs[^1].OrgNo}). "
                + $"Total {orgsChecked:N0} checked — Register off {registerFailed:N0}, Enhetsregisteret off {brregFailed:N0}, unknown in Enhetsregisteret {brregUnknown:N0}, new findings {newFindings:N0}.");

            if (!opts.CheckBrreg && opts.DelayMs > 0)
            {
                await Task.Delay(opts.DelayMs, ct);
            }
        }

        run.AddLog(batches >= budget
            ? $"Batch budget spent after {batches} batch(es). Run again with \"skip checked within days\" set to continue."
            : $"Register verification finished — {orgsChecked:N0} organizations checked, {newFindings:N0} new findings.");
    }

    /// <summary>
    /// A failed call for one organization is logged and leaves its Enhetsregisteret columns
    /// untouched, instead of stopping the run.
    /// </summary>
    private static async Task<BrregCheckResult?> CheckBrregAsync(
        BrregClient client,
        JobRun run,
        VerifyOrg org,
        IReadOnlyList<AmRoleEvent> am,
        IReadOnlyDictionary<Guid, VerifyEntity> entities,
        CancellationToken ct)
    {
        try
        {
            var roles = await client.GetRolesAsync(org.OrgNo, ct);
            return BrregVerifyCheck.Evaluate(roles, am, entities);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or ArgumentException or System.Text.Json.JsonException && !ct.IsCancellationRequested)
        {
            run.AddLog($"[{org.OrgNo}] Enhetsregisteret failed: {ex.Message}", isError: true);
            return null;
        }
    }

    private static async Task<List<VerifyOrg>> NextOrgsAsync(
        NpgsqlConnection acc,
        Guid after,
        int limit,
        DateTimeOffset? skipSince,
        RegisterVerifyOptions opts,
        CancellationToken ct)
    {
        // An organization is skipped only when every selected check ran after skipSince.
        var checks = new List<string>();
        if (opts.CheckRegister)
        {
            checks.Add("(s.registercheckedat IS NULL OR s.registercheckedat < @skipSince)");
        }

        if (opts.CheckBrreg)
        {
            checks.Add("(s.brregcheckedat IS NULL OR s.brregcheckedat < @skipSince)");
        }

        var skip = skipSince is null ? string.Empty : $"AND (s.entityid IS NULL OR {string.Join(" OR ", checks)})";

        var rows = await acc.QueryAsync<(Guid Id, string OrgNo, string? Name)>(new CommandDefinition(
            $"""
            SELECT e.id, e.organizationidentifier, e.name
            FROM dbo.entity e
            LEFT JOIN dbo.registerverifystatus s ON s.entityid = e.id
            WHERE e.organizationidentifier IS NOT NULL AND e.organizationidentifier <> ''
              AND e.id > @after
              {skip}
            ORDER BY e.id
            LIMIT @limit;
            """,
            new { after, limit, skipSince },
            commandTimeout: 0,
            cancellationToken: ct));

        return rows.Select(r => new VerifyOrg(r.Id, r.OrgNo, r.Name)).ToList();
    }
}
