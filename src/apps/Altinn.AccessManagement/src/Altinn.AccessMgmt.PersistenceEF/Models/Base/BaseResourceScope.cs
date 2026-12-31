using System.ComponentModel.DataAnnotations.Schema;
using Altinn.AccessMgmt.PersistenceEF.Models.Audit.Base;
using Altinn.AccessMgmt.PersistenceEF.Models.Extensions;

namespace Altinn.AccessMgmt.PersistenceEF.Models.Base;

/// <summary>
/// Maskinporten scope of a resource
/// </summary>
[NotMapped]
public class BaseResourceScope : BaseAudit
{
    private Guid _id;

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseResourceScope"/> class.
    /// </summary>
    public BaseResourceScope()
    {
        Id = Guid.CreateVersion7();
    }

    /// <summary>
    /// Identity
    /// </summary>
    public Guid Id
    {
        get
        {
            return _id;
        }

        set
        {
            if (!value.IsVersion7Uuid())
            {
                throw new ArgumentException("Id must be a version 7 UUID", nameof(value));
            }

            _id = value;
        }
    }

    /// <summary>
    /// Resource identity
    /// </summary>
    public Guid ResourceId { get; set; }

    /// <summary>
    /// Maskinporten scope, e.g. altinn:instances.read
    /// </summary>
    public string Scope { get; set; }
}
