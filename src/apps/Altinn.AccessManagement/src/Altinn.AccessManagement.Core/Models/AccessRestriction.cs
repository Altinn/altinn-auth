using System.Runtime.Serialization;
using System.Text.Json.Serialization;

namespace Altinn.AccessManagement.Core.Models
{
    /// <summary>
    /// Restricts which kinds of access are considered when looking up delegation changes.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum AccessRestriction
    {
        /// <summary>
        /// Default behavior. No restriction, all access is considered, including client-delegated access.
        /// </summary>
        [EnumMember(Value = "None")]
        None = 0,

        /// <summary>
        /// Only client-delegated access received through a specific via-party organization is considered.
        /// Applies to both access packages and resources.
        /// </summary>
        [EnumMember(Value = "ClientDelegation")]
        ClientDelegation = 1,

        /// <summary>
        /// Only access held directly by the subject (direct delegations and main-unit inheritance) is considered.
        /// Both client-delegated access and keyrole (org-to-org) inherited access are excluded.
        /// </summary>
        [EnumMember(Value = "DirectAndHierarchy")]
        DirectAndHierarchy = 2,

        /// <summary>
        /// Only access received through a specific via-party organization is considered: client-delegated access received
        /// through the via-party, and access inherited through a keyrole the subject holds in the via-party.
        /// Access given by the main unit of the party also applies to its subunits. Instance delegations are excluded.
        /// </summary>
        [EnumMember(Value = "ClientDelegationAndKeyRole")]
        ClientDelegationAndKeyRole = 3,
    }
}
