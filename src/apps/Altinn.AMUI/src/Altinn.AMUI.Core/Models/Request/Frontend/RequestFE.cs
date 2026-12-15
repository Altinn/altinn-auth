#nullable enable

using Altinn.AMUI.Core.Enums;
using Altinn.AMUI.Core.Models.Common.Frontend;
using Altinn.Authorization.ModelUtils;

namespace Altinn.AMUI.Core.Models.Request.Frontend
{
    /// <summary>
    /// Used to show requests in the frontend
    /// </summary>
    public class RequestFE
    {
        /// <summary>
        /// Request id
        /// </summary>
        public Guid Id { get; set; }

        /// <summary>
        /// Discriminator indicating the request type: "resource", "package"
        /// </summary>
        public required string Type { get; set; }

        /// <summary>
        /// Request status (e.g. draft, pending, approved, rejected, withdrawn). May hold values not known here
        /// </summary>
        public NonExhaustiveEnum<RequestStatus> Status { get; set; }

        /// <summary>
        /// Party that is requested to grant access
        /// </summary>
        public required PartyFE From { get; set; }

        /// <summary>
        /// Party that access is requested for
        /// </summary>
        public required PartyFE To { get; set; }

        /// <summary>
        /// The resource id access is requested for (requests are either for a resource or a package, so only one of ResourceId and PackageId will be set)
        /// </summary>
        public string? ResourceId { get; set; }

        /// <summary>
        /// The rights (right keys) requested for the resource. Empty or null when the whole resource is requested
        /// </summary>
        public IEnumerable<string>? RequestedRightKeys { get; set; }

        /// <summary>
        /// The rights (right keys) that were given when the request was approved. Null until the request is approved
        /// </summary>
        public IEnumerable<string>? ApprovedRightKeys { get; set; }

        /// <summary>
        /// The package id access is requested for (requests are either for a resource or a package, so only one of ResourceId and PackageId will be set)
        /// </summary>
        public string? PackageId { get; set; }

        /// <summary>
        /// Last updated
        /// </summary>
        public DateTimeOffset LastUpdated { get; set; }

        /// <summary>
        /// Last updated by name
        /// </summary>
        public string? LastUpdatedByName { get; set; }
    }
}