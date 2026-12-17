using Altinn.AccessMgmt.FFB.Config;
using Altinn.AccessMgmt.FFB.Jobs;
using Dapper;
using Microsoft.Extensions.Options;

namespace Altinn.AccessMgmt.FFB.Services.Tools;

/// <summary>
/// The result of verifying one organization on the page.
/// </summary>
public sealed record OrgVerifyResult(
    VerifyOrg Org,
    RegisterCheckResult Register,
    IReadOnlyDictionary<Guid, VerifyEntity> Entities);

/// <summary>
/// Verifies one organization's imported role assignments against Register, for the
/// register verification page. The job over all organizations is RegisterVerifyJob.
/// </summary>
public sealed class RegisterVerifyService(IOptions<EnvironmentsConfig> config)
{
    /// <summary>
    /// Runs the checks for one organization and returns the result without saving it.
    /// Reads <c>dbo_history.auditassignment</c> without an index on fromid, so it can take a
    /// few seconds in a large environment.
    /// </summary>
    public async Task<OrgVerifyResult> CheckAsync(string environment, Guid entityId, CancellationToken ct = default)
    {
        var repo = CreateRepo(environment);

        await using var acc = repo.CreateAccConnection();
        await using var reg = repo.CreateRegConnection();
        await acc.OpenAsync(ct);
        await reg.OpenAsync(ct);

        var org = await LoadOrgAsync(acc, entityId, ct);
        var roles = await RegisterVerifyData.LoadRegisterRolesAsync(reg, ct);
        var data = await RegisterVerifyData.LoadAsync(acc, reg, [org.Id], roles, historyTable: null, ct);

        var register = RegisterVerifyCheck.EvaluateRegister(org, data.AmEvents, data.RegisterEvents, roles, data.Entities);
        return new OrgVerifyResult(org, register, data.Entities);
    }

    /// <summary>
    /// Saves a result from <see cref="CheckAsync"/> to the status and finding tables, the same
    /// way the job does. Returns the number of new findings.
    /// </summary>
    public async Task<int> SaveAsync(string environment, OrgVerifyResult result, CancellationToken ct = default)
    {
        await using var acc = CreateRepo(environment).CreateAccConnection();
        await acc.OpenAsync(ct);
        return await RegisterVerifyData.SaveAsync(acc, result.Org, result.Register, ct);
    }

    private static async Task<VerifyOrg> LoadOrgAsync(Npgsql.NpgsqlConnection acc, Guid entityId, CancellationToken ct)
    {
        var row = await acc.QuerySingleOrDefaultAsync<(Guid Id, string? OrgNo, string? Name)>(new CommandDefinition(
            "SELECT id, organizationidentifier, name FROM dbo.entity WHERE id = @entityId;",
            new { entityId },
            cancellationToken: ct));

        if (row == default)
        {
            throw new InvalidOperationException($"Fant ingen entitet med id {entityId}.");
        }

        if (string.IsNullOrWhiteSpace(row.OrgNo))
        {
            throw new InvalidOperationException($"{row.Name ?? entityId.ToString()} er ikke en organisasjon (mangler organisasjonsnummer).");
        }

        return new VerifyOrg(row.Id, row.OrgNo, row.Name);
    }

    private DuoRepo CreateRepo(string environment)
    {
        var entry = config.Value.Environments
            .FirstOrDefault(e => string.Equals(e.Name, environment, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Miljøet \"{environment}\" finnes ikke i konfigurasjonen.");

        if (string.IsNullOrWhiteSpace(entry.AccessMgmt) || string.IsNullOrWhiteSpace(entry.Register))
        {
            throw new InvalidOperationException($"Miljøet \"{environment}\" mangler connection string til AccessMgmt eller Register.");
        }

        return new DuoRepo(entry.AccessMgmt, entry.Register);
    }
}
