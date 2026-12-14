using Altinn.AccessMgmt.PersistenceEF.Models;

namespace Altinn.AccessMgmt.Core.Models;

/// <summary>
/// Permission
/// </summary>
public class CompactPermission
{
    /// <summary>
    /// From party
    /// </summary>
    public required Entity From { get; set; }

    /// <summary>
    /// To party
    /// </summary>
    public required Entity To { get; set; }
}
