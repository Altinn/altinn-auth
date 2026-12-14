using System.Collections;

namespace Altinn.AccessMgmt.Core.Utils.Models;

/// <summary>
/// Response from db query
/// </summary>
/// <typeparam name="T"></typeparam>
public class QueryResponse<T> : IEnumerable<T>
{
    /// <summary>
    /// Rows converted to objects
    /// </summary>
    public required IEnumerable<T> Data { get; set; }

    /// <summary>
    /// Page information
    /// </summary>
    public required QueryPageInfo Page { get; set; }

    /// <inheritdoc />
    public IEnumerator<T> GetEnumerator() => Data.GetEnumerator();

    /// <inheritdoc />
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
