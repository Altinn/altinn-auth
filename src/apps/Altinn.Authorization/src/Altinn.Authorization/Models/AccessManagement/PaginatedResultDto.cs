using System.Diagnostics.CodeAnalysis;

namespace Altinn.Platform.Authorization.Models.AccessManagement;

/// <summary>
/// A page of results from an Access Management endpoint that returns a paginated result,
/// such as <c>enduser/authorizedparties</c>.
/// </summary>
/// <typeparam name="T">The type of the items in the page</typeparam>
[ExcludeFromCodeCoverage]
public class PaginatedResultDto<T>
{
    /// <summary>
    /// Gets or sets the links to other pages of the result
    /// </summary>
    public PaginatedResultLinksDto Links { get; set; }

    /// <summary>
    /// Gets or sets the items in this page
    /// </summary>
    public List<T> Items { get; set; } = [];
}

/// <summary>
/// Links to other pages of a <see cref="PaginatedResultDto{T}"/>.
/// </summary>
[ExcludeFromCodeCoverage]
public class PaginatedResultLinksDto
{
    /// <summary>
    /// Gets or sets the link to the next page, or <c>null</c> when this is the last page
    /// </summary>
    public string Next { get; set; }
}
