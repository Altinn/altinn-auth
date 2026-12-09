using Altinn.AMUI.Core.Models.ActivityLog;
using Altinn.AMUI.Core.Models.Common;

namespace Altinn.AMUI.Core.ClientInterfaces
{
    /// <summary>
    /// Client for the activity log endpoints of the access management API.
    /// </summary>
    public interface IActivityLogClient
    {
        /// <summary>
        /// Gets a page of the area's log entries for the party, newest first.
        /// </summary>
        /// <param name="area">The area: connections, request or maskinporten.</param>
        /// <param name="query">Anchor, filters and paging.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The page of entries and the link to the next page, if any.</returns>
        Task<PaginatedResult<ActivityLogDto>> GetActivityLog(string area, ActivityLogQuery query, CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets the values occurring in the party's slice of the area for one filter field.
        /// </summary>
        /// <param name="area">The area: connections, request or maskinporten.</param>
        /// <param name="field">The filter field, one of those the area offers (e.g. from, to, by, resource).</param>
        /// <param name="query">Anchor, filters, term and paging.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The page of values and the link to the next page, if any.</returns>
        Task<PaginatedResult<ActivityLogFilterValueDto>> GetFilterValues(string area, string field, ActivityLogFilterValuesQuery query, CancellationToken cancellationToken = default);

        /// <summary>
        /// Gets the filter fields the area offers, i.e. the fields <see cref="GetFilterValues"/> accepts for it.
        /// </summary>
        /// <param name="area">The area: connections, request or maskinporten.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The field names as the API spells them (e.g. From, To, By, Resource).</returns>
        Task<IEnumerable<string>> GetFilterFields(string area, CancellationToken cancellationToken = default);
    }
}
