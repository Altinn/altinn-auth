using Altinn.AccessMgmt.FFB.Services.Contracts;
using Altinn.AccessMgmt.PersistenceEF.Contexts;
using Altinn.AccessMgmt.PersistenceEF.Queries;
using Altinn.Authorization.Api.Contracts.AccessManagement.ActivityLog;
using Microsoft.Extensions.Caching.Memory;

namespace Altinn.AccessMgmt.FFB.Services.PageData;

/// <summary>
/// Runs ActivityLogQuery against an environment for the activity log page: the entry query
/// and the filter value lookups its filter pickers use. Each environment has its own resources,
/// so the role, package and resource name cache lives for one call and is never shared.
/// </summary>
public sealed class ActivityLogPageService(IEnvironmentDbContextFactory dbFactory)
{
    public async Task<ActivityLogQueryPage> QueryAsync(
        string environment,
        ActivityLogQueryFilter filter,
        int pageSize,
        int pageNumber,
        CancellationToken ct = default)
    {
        using var db = dbFactory.CreateContext(environment);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var query = new ActivityLogQuery(db, new ActivityLogNameResolver(db, cache));

        return await query.GetAsync(filter, pageSize, pageNumber, ct);
    }

    public async Task<ActivityLogFilterValueQueryPage> FilterValuesAsync(
        string environment,
        ActivityLogFilterField field,
        ActivityLogQueryFilter filter,
        string? term,
        int pageSize,
        CancellationToken ct = default)
    {
        using var db = dbFactory.CreateContext(environment);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var query = new ActivityLogQuery(db, new ActivityLogNameResolver(db, cache));

        return await query.GetFilterValuesAsync(field, filter, term, ActivityLogFilterValueOrder.Name, pageSize, 0, cancellationToken: ct);
    }
}
