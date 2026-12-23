using System.ComponentModel.DataAnnotations.Schema;
using Altinn.AccessMgmt.PersistenceEF.Models.Audit.Base;
using Altinn.AccessMgmt.PersistenceEF.Models.Extensions;

namespace Altinn.AccessMgmt.PersistenceEF.Models.Base;

/// <summary>
/// Instances added to an assignment
/// </summary>
[NotMapped]
public class BaseAssignmentInstance : BaseAudit
{
    private Guid _id;

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseAssignmentInstance"/> class.
    /// </summary>
    public BaseAssignmentInstance()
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
    /// Assignment identity
    /// </summary>
    public Guid AssignmentId { get; set; }

    /// <summary>
    /// Resource identifier
    /// </summary>
    public Guid ResourceId { get; set; }

    /// <summary>
    /// Path for policy file
    /// </summary>
    public string PolicyPath { get; set; }

    /// <summary>
    /// Policy version
    /// </summary>
    public string PolicyVersion { get; set; }

    /// <summary>
    /// Instance identifier
    /// </summary>
    public string InstanceId { get; set; }

    /// <summary>
    /// Legacy DelegationChangeId
    /// </summary>
    public int DelegationChangeId { get; set; }

    /// <summary>
    /// Gets or sets the unique identifier that specifies the source type of the instance delegation.
    /// </summary>
    public Guid InstanceSourceTypeId { get; set; }

    /// <summary>
    /// Determines whether the specified object is equal to the current object.
    /// Equality is based on the assignment, resource, and instance identifier.
    /// </summary>
    public override bool Equals(object obj)
    {
        if (obj is not BaseAssignmentInstance other)
        {
            return false;
        }

        return AssignmentId == other.AssignmentId &&
               ResourceId == other.ResourceId &&
               InstanceId == other.InstanceId;
    }

    /// <summary>
    /// Serves as the default hash function.
    /// </summary>
    public override int GetHashCode()
    {
        return HashCode.Combine(AssignmentId, ResourceId, InstanceId);
    }
}
