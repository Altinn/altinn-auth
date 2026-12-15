using System.Net;
using Altinn.Authorization.ProblemDetails;

namespace Altinn.AMUI.Core.Constants
{
    /// <summary>
    /// Validation problem descriptors for the Access management UI BFF.
    /// </summary>
    public static class AmProblem
    {
        private static readonly ValidationErrorDescriptorFactory _factory
      = ValidationErrorDescriptorFactory.New("AM");

        /// <summary>
        /// The field is required.
        /// </summary>
        public static ValidationErrorDescriptor Required => StdValidationErrors.Required;

        /// <summary>
        /// Gets a validation error descriptor for when an invalid Resource is provided.
        /// </summary>
        public static ValidationErrorDescriptor InvalidResource { get; }
            = _factory.Create(2, $"Resource must be valid.");

        /// <summary>
        /// Gets a validation error descriptor for when delegation is attempted to an unsupported unit type.
        /// </summary>
        public static ValidationErrorDescriptor InvalidUnitType { get; }
            = _factory.Create(28, "Cannot delegate to the selected unit type.");

        /// <summary>
        /// Gets a validation error descriptor for when the entity type is not allowed for the operation.
        /// </summary>
        public static ValidationErrorDescriptor DisallowedEntityType { get; }
            = _factory.Create(8, "This entity type is not allowed here.");

        /// <summary>
        /// Gets a validation error descriptor for when the given identifiers, such as person identifier and last name, match no one.
        /// </summary>
        public static ValidationErrorDescriptor InvalidExternalIdentifiers { get; }
            = _factory.Create(34, "Given external identifiers yielded empty result.");

        /// <summary>
        /// Gets a validation error descriptor for when a request cannot change status, such as approving a request that is already handled or withdrawn.
        /// </summary>
        public static ValidationErrorDescriptor RequestUnsupportedStatusUpdate { get; }
            = _factory.Create(36, "Request does not support this status update.");

        /// <summary>
        /// Gets a validation error descriptor for when a right key does not exist in the policy of the resource.
        /// </summary>
        public static ValidationErrorDescriptor RightKeyNotFound { get; }
            = _factory.Create(54, "One or more right keys do not exist in the resource policy.");

        /// <summary>
        /// Gets a validation error descriptor for when a right key cannot be delegated.
        /// </summary>
        public static ValidationErrorDescriptor RightKeyNotDelegable { get; }
            = _factory.Create(55, "One or more right keys cannot be delegated.");

        /// <summary>
        /// Gets a validation error descriptor for when the logged-in user cannot delegate a right key.
        /// </summary>
        public static ValidationErrorDescriptor RightKeyNotDelegableByUser { get; }
            = _factory.Create(56, "One or more right keys cannot be delegated by the authenticated user.");
    }
}
