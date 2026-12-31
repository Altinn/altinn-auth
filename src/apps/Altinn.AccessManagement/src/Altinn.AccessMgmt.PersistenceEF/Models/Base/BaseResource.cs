using System.ComponentModel.DataAnnotations.Schema;
using Altinn.AccessMgmt.PersistenceEF.Models.Audit.Base;
using Altinn.AccessMgmt.PersistenceEF.Models.Contracts;
using Altinn.AccessMgmt.PersistenceEF.Models.Extensions;
using Altinn.Authorization.Api.Contracts.ResourceRegistry.Enums;

namespace Altinn.AccessMgmt.PersistenceEF.Models.Base;

/// <summary>
/// Resource
/// </summary>
[NotMapped]
public class BaseResource : BaseAudit, IEntityId
{
    private Guid _id;

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseResource"/> class.
    /// </summary>
    public BaseResource()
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
    /// ProviderId
    /// </summary>
    public Guid ProviderId { get; set; }

    /// <summary>
    /// TypeId
    /// </summary>
    public Guid TypeId { get; set; }

    /// <summary>
    /// Name
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// Description
    /// </summary>
    public string Description { get; set; }

    /// <summary>
    /// Description of the rights the resource grants, shown when delegating it
    /// </summary>
    public string? RightDescription { get; set; }

    /// <summary>
    /// Reference identifier
    /// </summary>
    public string RefId { get; set; }

    /// <summary>
    /// Whether the resource can be delegated
    /// </summary>
    public bool Delegable { get; set; } = true;

    /// <summary>
    /// Access list mode
    /// </summary>
    public ResourceAccessListMode AccessListMode { get; set; }
}
