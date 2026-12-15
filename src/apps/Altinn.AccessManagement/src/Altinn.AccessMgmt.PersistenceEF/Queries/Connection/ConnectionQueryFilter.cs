namespace Altinn.AccessMgmt.PersistenceEF.Queries.Connection;

/// <summary>
/// Represents a filter for querying connections based on various criteria.
/// </summary>
/// <remarks>This class provides properties to specify different filtering criteria for connection queries, such
/// as filtering by IDs of entities involved in the connection, roles, packages, and resources. It also includes options
/// to control the inclusion of additional data.</remarks>
public sealed class ConnectionQueryFilter
{
    /// <summary>
    /// Gets the collection of source identifiers.
    /// </summary>
    public IReadOnlyCollection<Guid> FromIds { get; init; }

    /// <summary>
    /// Gets the collection of destination identifiers.
    /// </summary>
    public IReadOnlyCollection<Guid> ToIds { get; init; }

    /// <summary>
    /// Gets the collection of via identifiers.
    /// </summary>
    public IReadOnlyCollection<Guid> ViaIds { get; init; }

    /// <summary>
    /// Gets the collection of via role identifiers.
    /// </summary>
    public IReadOnlyCollection<Guid> ViaRoleIds { get; init; }

    /// <summary>
    /// Gets the collection of role identifiers.
    /// </summary>
    public IReadOnlyCollection<Guid> RoleIds { get; init; }

    /// <summary>
    /// Gets the collection of role identifiers.
    /// </summary>
    public IReadOnlyCollection<Guid> ExcludeRoleIds { get; init; }

    /// <summary>
    /// Gets the collection of package identifiers.
    /// </summary>
    public IReadOnlyCollection<Guid> PackageIds { get; init; }

    /// <summary>
    /// Gets the collection of resource identifiers.
    /// </summary>
    public IReadOnlyCollection<Guid> ResourceIds { get; init; }

    /// <summary>
    /// Gets the collection of instance identifiers.
    /// </summary>
    public IReadOnlyCollection<string> InstanceIds { get; init; }

    /// <summary>
    /// Gets or sets a value indicating whether to enrich entities with more details.
    /// </summary>
    public bool EnrichEntities { get; init; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to include packages.
    /// </summary>
    public bool IncludePackages { get; init; } = false;

    /// <summary>
    /// Gets or sets a value indicating whether to include resources.
    /// </summary>
    public bool IncludeResources { get; init; } = false;

    /// <summary>
    /// Gets or sets a value indicating whether to include delegation resources from client delegations.
    /// </summary>
    public bool IncludeDelegationResources { get; init; } = false;

    /// <summary>
    /// Gets or sets a value indicating whether to include instances.
    /// </summary>
    public bool IncludeInstances { get; init; } = false;

    /// <summary>
    /// Gets or sets a value indicating whether to include instances controlled by the Altinn Apps themselves (brukerstyrt signering etc.).
    /// </summary>
    public bool IncludeAppControlledInstances { get; init; } = false;

    /// <summary>
    /// Gets or sets a value indicating whether to include resources connected to packages.
    /// </summary>
    public bool EnrichPackageResources { get; init; } = false;

    /// <summary>
    /// Gets or sets a value indicating whether to read who last changed each assignment package, resource and instance, and when.
    /// The values come from the audit columns on the assignment tables themselves, never from the history tables.
    /// Off by default because reading them turns index-only scans into index scans with heap lookups.
    /// </summary>
    public bool IncludeChangeInfo { get; init; } = false;

    /// <summary>
    /// Gets or sets a value indicating whether to exclude connections to deleted parties.
    /// Applies to the party on the other side of the query: <see cref="ConnectionQueryRecord.From"/> for
    /// <see cref="ConnectionQueryDirection.FromOthers"/> and <see cref="ConnectionQueryRecord.To"/> for
    /// <see cref="ConnectionQueryDirection.ToOthers"/>.
    /// Only the party's own deletion status is checked, not its main unit's: an active subunit of a deleted main unit is kept
    /// when the connection is given by the subunit itself. In FromOthers, connections that a subunit inherits from a deleted
    /// main unit are excluded, since the main unit that gave them is deleted. ToOthers does not apply this rule: a query from an
    /// active subunit still returns connections inherited from its deleted main unit (see issue #4921).
    /// Takes precedence over <see cref="IncludeAdosSubunitInheritance"/>: a deleted ADOS entity is always excluded, whether or not
    /// ADOS subunit inheritance is enabled.
    /// </summary>
    public bool ExcludeDeleted { get; init; } = false;

    /// <summary>
    /// Gets or sets a value indicating whether to include connections from delegations.
    /// </summary>
    public bool IncludeDelegation { get; init; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to include connections calculated by keyrole.
    /// </summary>
    public bool IncludeKeyRole { get; init; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to include sub-connections.
    /// </summary>
    public bool IncludeSubConnections { get; init; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to include connections to the innehaver (owner) of an ENK,
    /// derived from an auditor or accountant connection to the ENK. Independent of <see cref="IncludeSubConnections"/>,
    /// since the innehaver is a person and not a subunit.
    /// </summary>
    public bool IncludeInnehaverConnections { get; init; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to include connections through main unit
    /// </summary>
    public bool IncludeMainUnitConnections { get; init; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether ADOS (administrative unit - public sector) entities should be
    /// treated as subunits that inherit mainunit access, equal to BEDR/AAFY. When <c>false</c>, ADOS entities
    /// are excluded from hierarchy-based inheritance even if their <c>ParentId</c> is set, making the behavior
    /// reversible via feature toggle without clearing stored parent references.
    /// </summary>
    public bool IncludeAdosSubunitInheritance { get; set; } = false;

    /// <summary>
    /// Gets or sets a value indicating whether Altinn 2 roles should be excluded from the result.
    /// When <c>true</c>, assignments of Altinn 2 roles and rolemap-derived roles (which are all Altinn 2 roles)
    /// are excluded. Set by <see cref="ConnectionQuery"/> from the application lifecycle feature configuration.
    /// </summary>
    public bool ExcludeAltinn2Roles { get; set; } = false;

    /// <summary>
    /// Returns true if at least one filter is provided.
    /// </summary>
    public bool HasAny =>
        FromIds?.Count > 0 ||
        ToIds?.Count > 0 ||
        RoleIds?.Count > 0 ||
        PackageIds?.Count > 0 ||
        ResourceIds?.Count > 0 ||
        InstanceIds?.Count > 0;

    /// <summary>
    /// Ensures that at least one filter parameter is set.
    /// </summary>
    public void Validate()
    {
        // Add more validation
        if (!HasAny)
        {
            throw new ArgumentException("At least one filter parameter must be set.");
        }
    }
}
