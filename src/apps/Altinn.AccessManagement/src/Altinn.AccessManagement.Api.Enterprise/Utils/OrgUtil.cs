using System.Security.Claims;
using System.Text.Json;
using Altinn.AccessManagement.Core.Models.Consent;
using Altinn.AccessManagement.Core.Models.ResourceRegistry;
using Altinn.Authorization.Api.Contracts.Register;

namespace Altinn.AccessManagement.Api.Enterprise.Utils
{
    /// <summary>
    /// Utility class for user related operations
    /// </summary>
    public static class OrgUtil
    {
        /// <summary>
        /// Returns the scopes for the Maskinporten client from the claims principal.
        /// </summary>
        public static string? GetMaskinportenScopes(ClaimsPrincipal claimsPrincipal)
        {
            string? scopes = claimsPrincipal.FindFirstValue("scope");
            return scopes;
        }

        /// <summary>
        /// Tells whether the scope claim holds the given scope. Scopes are separated by spaces and
        /// matched exactly, so a scope that only starts with the given one does not count.
        /// </summary>
        public static bool HasScope(ClaimsPrincipal claimsPrincipal, string scope)
        {
            string? scopes = GetMaskinportenScopes(claimsPrincipal);
            if (string.IsNullOrWhiteSpace(scopes))
            {
                return false;
            }

            return scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(scope, StringComparer.Ordinal);
        }

        /// <summary>
        /// Tells whether the organization is the owner (competent authority) of the resource.
        /// A resource without a registered owner is owned by no one.
        /// </summary>
        public static bool IsResourceOwner(ConsentPartyUrn party, ServiceResource? resource)
        {
            string? owner = resource?.HasCompetentAuthority?.Organization;
            if (string.IsNullOrWhiteSpace(owner))
            {
                return false;
            }

            return party.IsOrganizationId(out OrganizationNumber? organizationNumber)
                && organizationNumber is not null
                && organizationNumber.Equals(owner);
        }

        /// <summary>
        /// Returns orgnumber for the consumer party from the claims principal.
        /// </summary>
        public static ConsentPartyUrn? GetAuthenticatedParty(ClaimsPrincipal claimsPrincipal)
        {
            string? consumerJson = claimsPrincipal.FindFirstValue("consumer");
            if (string.IsNullOrWhiteSpace(consumerJson))
            {
                return null;
            }

            try
            {
                using var doc = JsonDocument.Parse(consumerJson);
                return GetOrg(doc);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// Return supplier party from the claims principal.
        /// </summary>
        public static ConsentPartyUrn? GetSupplierParty(ClaimsPrincipal claimsPrincipal)
        {
            string? consumerJson = claimsPrincipal.FindFirstValue("supplier");
            if (string.IsNullOrWhiteSpace(consumerJson))
            {
                return null;
            }

            try
            {
                using JsonDocument doc = JsonDocument.Parse(consumerJson);
                return GetOrg(doc);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static ConsentPartyUrn? GetOrg(JsonDocument doc)
        {
            var root = doc.RootElement;

            if (!root.TryGetProperty("ID", out var idElement) ||
                !root.TryGetProperty("authority", out var authorityElement))
            {
                return null;
            }

            var consumerAuthority = authorityElement.GetString();
            if (!string.Equals(consumerAuthority, "iso6523-actorid-upis", StringComparison.Ordinal))
            {
                return null;
            }

            var consumerId = idElement.GetString();
            if (string.IsNullOrEmpty(consumerId) || !consumerId.Contains(':'))
            {
                return null;
            }

            var parts = consumerId.Split(':');
            if (parts.Length != 2 || string.IsNullOrWhiteSpace(parts[1]))
            {
                return null;
            }

            var organisationNumber = parts[1];
            return ConsentPartyUrn.OrganizationId.Create(OrganizationNumber.Parse(organisationNumber));
        }
    }
}
