using Altinn.AccessMgmt.FFB.Services.Contracts;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Microsoft.EntityFrameworkCore;

namespace Altinn.AccessMgmt.FFB.Services.Tools;

/// <summary>
/// Which status rows to list.
/// </summary>
public enum RegisterVerifyStatusFilter
{
    All,
    RegisterOff,
    BrregOff,
    AnyOff,
    NotManuallyVerified,
    ManuallyVerified,
}

/// <summary>
/// Totals over the status table.
/// </summary>
public sealed record RegisterVerifySummary(int Total, int RegisterOff, int BrregOff, int ManuallyVerified, int Findings, int UnverifiedFindings);

/// <summary>
/// Reads and updates the results of the register verification: <c>dbo.registerverifystatus</c>
/// and <c>dbo.registerverifyfinding</c>, including the manual verification of each.
/// </summary>
public sealed class RegisterVerifyResultsService(IEnvironmentDbContextFactory dbFactory)
{
    public async Task<RegisterVerifySummary> GetSummaryAsync(string environment, CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateContext(environment);

        var status = db.RegisterVerifyStatus.AsNoTracking();
        var findings = db.RegisterVerifyFindings.AsNoTracking();

        return new RegisterVerifySummary(
            await status.CountAsync(ct),
            await status.CountAsync(s => s.RegisterOk == false, ct),
            await status.CountAsync(s => s.BrregOk == false, ct),
            await status.CountAsync(s => s.ManuallyVerified, ct),
            await findings.CountAsync(ct),
            await findings.CountAsync(f => f.VerifiedAt == null, ct));
    }

    public async Task<List<RegisterVerifyStatus>> ListStatusAsync(
        string environment,
        string? orgNo,
        RegisterVerifyStatusFilter filter,
        int limit,
        CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateContext(environment);

        var query = db.RegisterVerifyStatus.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(orgNo))
        {
            query = query.Where(s => s.OrgNo == orgNo.Trim());
        }

        query = filter switch
        {
            RegisterVerifyStatusFilter.RegisterOff => query.Where(s => s.RegisterOk == false),
            RegisterVerifyStatusFilter.BrregOff => query.Where(s => s.BrregOk == false),
            RegisterVerifyStatusFilter.AnyOff => query.Where(s => s.RegisterOk == false || s.BrregOk == false),
            RegisterVerifyStatusFilter.NotManuallyVerified => query.Where(s => !s.ManuallyVerified),
            RegisterVerifyStatusFilter.ManuallyVerified => query.Where(s => s.ManuallyVerified),
            _ => query,
        };

        return await query.OrderByDescending(s => s.CheckedAt).Take(limit).ToListAsync(ct);
    }

    public async Task<List<RegisterVerifyFinding>> ListFindingsAsync(
        string environment,
        string? orgNo,
        string? type,
        bool onlyUnverified,
        int limit,
        CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateContext(environment);

        var query = db.RegisterVerifyFindings.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(orgNo))
        {
            query = query.Where(f => f.OrgNo == orgNo.Trim());
        }

        if (!string.IsNullOrWhiteSpace(type))
        {
            query = query.Where(f => f.Type == type);
        }

        if (onlyUnverified)
        {
            query = query.Where(f => f.VerifiedAt == null);
        }

        return await query.OrderByDescending(f => f.RegisteredAt).Take(limit).ToListAsync(ct);
    }

    /// <summary>
    /// Sets or clears the manual verification of an organization. Clearing also clears who,
    /// when and the comment. Uses ExecuteUpdate, as the tables have no audit columns.
    /// </summary>
    public async Task SetManualVerificationAsync(string environment, Guid entityId, bool verified, string? by, string? comment, CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateContext(environment);

        DateTimeOffset? at = verified ? DateTimeOffset.UtcNow : null;
        var newBy = verified ? by : null;
        var newComment = verified ? comment : null;

        var updated = await db.RegisterVerifyStatus
            .Where(s => s.EntityId == entityId)
            .ExecuteUpdateAsync(
                u => u
                    .SetProperty(s => s.ManuallyVerified, verified)
                    .SetProperty(s => s.ManuallyVerifiedAt, at)
                    .SetProperty(s => s.ManuallyVerifiedBy, newBy)
                    .SetProperty(s => s.ManualComment, newComment),
                ct);

        if (updated == 0)
        {
            throw new InvalidOperationException($"Ingen statusrad for {entityId}.");
        }
    }

    /// <summary>
    /// Marks a finding as looked at, or clears that when <paramref name="by"/> is null.
    /// </summary>
    public async Task SetFindingVerifiedAsync(string environment, Guid findingId, string? by, string? comment, CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateContext(environment);

        DateTimeOffset? at = by is null ? null : DateTimeOffset.UtcNow;
        var newComment = by is null ? null : comment;

        var updated = await db.RegisterVerifyFindings
            .Where(f => f.Id == findingId)
            .ExecuteUpdateAsync(
                u => u
                    .SetProperty(f => f.VerifiedAt, at)
                    .SetProperty(f => f.VerifiedBy, by)
                    .SetProperty(f => f.VerifiedComment, newComment),
                ct);

        if (updated == 0)
        {
            throw new InvalidOperationException($"Fant ikke funnet {findingId}.");
        }
    }
}
