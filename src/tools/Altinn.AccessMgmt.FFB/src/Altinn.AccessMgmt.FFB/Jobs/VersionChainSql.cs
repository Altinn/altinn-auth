namespace Altinn.AccessMgmt.FFB.Jobs;

/// <summary>
/// Rebuilds the version chains of an audited table: the live row and its
/// <c>dbo_history</c> twins per id, ordered by validity. Shared by the activity log backfill
/// and the register verification.
/// </summary>
public static class VersionChainSql
{
    /// <summary>
    /// Builds the <c>versions</c> and <c>chain</c> CTEs, starting with <c>WITH</c>. Each chain
    /// row carries <c>verno</c> (1 = first version), <c>vercount</c> and <c>is_live</c>; a chain
    /// whose last version is not live is a deleted row.
    /// </summary>
    /// <param name="table">The table name in <c>dbo</c>, e.g. <c>assignment</c>.</param>
    /// <param name="dataColumns">The data columns to carry, including <c>id</c>.</param>
    /// <param name="leadColumns">Extra window columns over <c>w</c>, starting with a comma; empty for none.</param>
    /// <param name="filter">
    /// An optional WHERE clause applied to both the live and the history table. Filter on
    /// columns that never change within a chain, like <c>id</c>, so every chain stays whole.
    /// </param>
    /// <param name="historyTable">The history source; defaults to <c>dbo_history.audit{table}</c>.</param>
    public static string Build(string table, string dataColumns, string leadColumns, string filter = "", string? historyTable = null) => $"""
        WITH versions AS (
            SELECT {dataColumns}, audit_validfrom, NULL::timestamptz AS audit_validto,
                   audit_changedby, audit_changedbysystem, audit_changeoperation,
                   NULL::uuid AS audit_deletedby, NULL::uuid AS audit_deletedbysystem, NULL::text AS audit_deleteoperation,
                   true AS is_live
            FROM dbo.{table}
            {filter}
            UNION ALL
            SELECT {dataColumns}, audit_validfrom, audit_validto,
                   audit_changedby, audit_changedbysystem, audit_changeoperation,
                   audit_deletedby, audit_deletedbysystem, audit_deleteoperation,
                   false AS is_live
            FROM {historyTable ?? $"dbo_history.audit{table}"}
            {filter}
        ),
        chain AS (
            SELECT v.*,
                   row_number() OVER w AS verno,
                   count(*) OVER (PARTITION BY id) AS vercount{leadColumns}
            FROM versions v
            WINDOW w AS (PARTITION BY id ORDER BY audit_validfrom, audit_validto NULLS LAST, is_live)
        )
        """;
}
