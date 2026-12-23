#nullable enable

namespace Altinn.ResourceRegistry.Core.Models.Versioned;

/// <summary>
/// A condition for a <see cref="IVersionEquatable{T}"/>.
/// </summary>
/// <typeparam name="T">The version type.</typeparam>
public interface IVersionedEntityCondition<T>
    where T : notnull
{
    /// <summary>
    /// Validate all request conditions against an entity,
    /// short-circuiting if any of the conditions return
    /// <see cref="VersionedEntityConditionResult.Failed"/>.
    /// </summary>
    /// <typeparam name="TEntity">The entity type</typeparam>
    /// <param name="entity">The entity</param>
    /// <returns>A <see cref="VersionedEntityConditionResult"/></returns>
    VersionedEntityConditionResult Validate<TEntity>(TEntity entity)
        where TEntity : notnull, IVersionEquatable<T>;
}
