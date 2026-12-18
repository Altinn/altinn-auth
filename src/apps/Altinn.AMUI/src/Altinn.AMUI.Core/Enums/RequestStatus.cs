using System.Text.Json.Serialization;

namespace Altinn.AMUI.Core.Enums
{
    /// <summary>
    /// Request status
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum RequestStatus
    {
        /// <summary>
        /// Not set
        /// </summary>
        None = 0,

        /// <summary>
        /// Not ready to be processed
        /// </summary>
        Draft = 1,

        /// <summary>
        /// Waiting for processing
        /// </summary>
        Pending = 2,

        /// <summary>
        /// Request is approved
        /// </summary>
        Approved = 3,

        /// <summary>
        /// Request is rejected
        /// </summary>
        Rejected = 4,

        /// <summary>
        /// Request is withdrawn by the requester, and will not be processed
        /// </summary>
        Withdrawn = 5,

        /// <summary>
        /// Request is approved, but with other rights than requested
        /// </summary>
        ApprovedWithAdjustments = 6
    }
}