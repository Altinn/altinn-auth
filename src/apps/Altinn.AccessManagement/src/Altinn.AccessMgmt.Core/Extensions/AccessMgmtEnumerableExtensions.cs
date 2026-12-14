namespace Altinn.AccessMgmt.Core.Extensions;

public static class AccessMgmtEnumerableExtensions
{
    extension<T>(IEnumerable<T?> source)
        where T : class
    {
        /// <summary>
        /// Filters out null values from the collection.
        /// </summary>
        /// <returns>A collection with all non-null items</returns>
        public IEnumerable<T> WhereNotNull()
        {
            return source.Where(item => item is not null)!;
        }
    }
}
