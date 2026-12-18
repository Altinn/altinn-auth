using System.Linq;
using Altinn.AMUI.Core.Models;
using Altinn.AMUI.Core.Models.AccessManagement;
using Altinn.AMUI.Core.Models.AccessPackage;
using Altinn.AMUI.Core.Models.AccessPackage.Frontend;
using Altinn.AMUI.Core.Models.Common;
using Altinn.AMUI.Core.Models.Common.Frontend;
using Altinn.AMUI.Core.Models.Consent;
using Altinn.AMUI.Core.Models.Consent.Frontend;
using Altinn.AMUI.Core.Models.Dialogporten;
using Altinn.AMUI.Core.Models.InstanceDelegation;
using Altinn.AMUI.Core.Models.InstanceDelegation.Frontend;
using Altinn.AMUI.Core.Models.Profile;
using Altinn.AMUI.Core.Models.Request.Frontend;
using Altinn.AMUI.Core.Models.ResourceRegistry;
using Altinn.AMUI.Core.Models.ResourceRegistry.Frontend;
using Altinn.AMUI.Core.Models.Role;
using Altinn.AMUI.Core.Models.Role.Frontend;
using Altinn.AMUI.Core.Models.SingleRight;
using Altinn.AMUI.Core.Models.SingleRight.Frontend;
using Altinn.AMUI.Core.Models.SystemUser.Frontend;
using Altinn.AMUI.Core.Models.User;
using Microsoft.AspNetCore.Mvc;

namespace Altinn.AMUI.Tests.Utils
{
    /// <summary>
    ///     Class with methods that can help with assertions of larger objects.
    /// </summary>
    public static class AssertionUtil
    {
        /// <summary>
        ///     Asserts that two collections of objects have the same property values in the same positions.
        /// </summary>
        /// <typeparam name="T">The Type</typeparam>
        /// <param name="expected">A collection of expected instances</param>
        /// <param name="actual">The collection of actual instances</param>
        /// <param name="assertMethod">The assertion method to be used</param>
        public static void AssertCollections<T>(ICollection<T> expected, ICollection<T> actual, Action<T, T> assertMethod)
        {
            if (expected == null)
            {
                Assert.Null(actual);
                return;
            }

            Assert.Equal(expected.Count, actual.Count);

            Dictionary<int, T> expectedDict = new Dictionary<int, T>();
            Dictionary<int, T> actualDict = new Dictionary<int, T>();

            int i = 1;
            foreach (T ex in expected)
            {
                expectedDict.Add(i, ex);
                i++;
            }

            i = 1;
            foreach (T ac in actual)
            {
                actualDict.Add(i, ac);
                i++;
            }

            foreach (int key in expectedDict.Keys)
            {
                assertMethod(expectedDict[key], actualDict[key]);
            }
        }

        /// <summary>
        ///     Assert that two <see cref="NotificationAddressResponse" /> have the same property in the same positions.
        /// </summary>
        /// <param name="expected">An instance with the expected values.</param>
        /// <param name="actual">The instance to verify.</param>
        public static void AssertEqual(NotificationAddressResponse expected, NotificationAddressResponse actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.CountryCode, actual.CountryCode);
            Assert.Equal(expected.Phone, actual.Phone);
            Assert.Equal(expected.Email, actual.Email);
            Assert.Equal(expected.NotificationAddressId, actual.NotificationAddressId);
        }

        /// <summary>
        ///     Assert that two <see cref="CompetentAuthority" /> have the same property in the same positions.
        /// </summary>
        /// <param name="expected">An instance with the expected values.</param>
        /// <param name="actual">The instance to verify.</param>
        public static void AssertEqual(CompetentAuthority expected, CompetentAuthority actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected?.Orgcode, actual.Orgcode);
            Assert.Equal(expected?.Organization, actual.Organization);
            Assert.Equal(expected?.Name, actual.Name);
        }

        /// <summary>
        ///     Assert that two <see cref="ServiceResource" /> have the same property in the same positions.
        /// </summary>
        /// <param name="expected">An instance with the expected values.</param>
        /// <param name="actual">The instance to verify.</param>
        public static void AssertEqual(ServiceResourceFE expected, ServiceResourceFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Identifier, actual.Identifier);
            Assert.Equal(expected.Title, actual.Title);
            Assert.Equal(expected.Description, actual.Description);
            Assert.Equal(expected.RightDescription, actual.RightDescription);
            Assert.Equal(expected.Delegable, actual.Delegable);
            Assert.Equal(expected.Visible, actual.Visible);
            Assert.Equal(expected.ResourceOwnerName, actual.ResourceOwnerName);
            Assert.Equal(expected.ResourceOwnerOrgNumber, actual.ResourceOwnerOrgNumber);
            Assert.Equal(expected.ResourceOwnerOrgcode, actual.ResourceOwnerOrgcode);
            Assert.Equal(expected.ResourceOwnerLogoUrl, actual.ResourceOwnerLogoUrl);
            Assert.Equal(expected.Homepage, actual.Homepage);
            Assert.Equal(expected.Status, actual.Status);
            Assert.Equal(expected.ResourceType, actual.ResourceType);
            AssertEqual(expected.ContactPoints, actual.ContactPoints);
            Assert.Equal(expected.ResourceReferences?.Count, actual.ResourceReferences?.Count);
            AssertEqual(expected.ResourceReferences, actual.ResourceReferences);
        }

        /// <summary>
        ///     Assert that two <see cref="AccessPackageFE" /> have the same property in the same positions.
        /// </summary>
        /// <param name="expected">An instance with the expected values.</param>
        /// <param name="actual">The instance to verify.</param>
        public static void AssertEqual(AccessPackageFE expected, AccessPackageFE actual)
        {
            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.Urn, actual.Urn);
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.Description, actual.Description);
            AssertCollections(expected.Resources, actual.Resources, AssertEqual);
            AssertCollections(expected.Permissions, actual.Permissions, AssertEqual);
        }

        /// <summary>
        ///     Assert that two <see cref="InstanceRightsFE" /> have the same property values.
        /// </summary>
        /// <param name="expected">An instance with the expected values.</param>
        /// <param name="actual">The instance to verify.</param>
        public static void AssertEqual(InstanceRightsFE expected, InstanceRightsFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            AssertEqual(expected.Resource, actual.Resource);
            AssertEqual(expected.Instance, actual.Instance);
            AssertCollections(expected.DirectRights, actual.DirectRights, AssertEqual);
            AssertCollections(expected.IndirectRights, actual.IndirectRights, AssertEqual);
        }

        /// <summary>
        ///     Assert that two <see cref="InstanceDelegation" /> have the same property values.
        /// </summary>
        /// <param name="expected">An instance with the expected values.</param>
        /// <param name="actual">The instance to verify.</param>
        public static void AssertEqual(InstanceDelegation expected, InstanceDelegation actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            AssertEqual(expected.Resource, actual.Resource);
            AssertEqual(expected.Instance, actual.Instance);
            AssertCollections(expected.Permissions, actual.Permissions, AssertEqual);
            AssertEqual(expected.DialogLookup, actual.DialogLookup);
        }

        /// <summary>
        ///     Assert that two <see cref="DialogLookup" /> have the same property values.
        /// </summary>
        /// <param name="expected">An instance with the expected values.</param>
        /// <param name="actual">The instance to verify.</param>
        public static void AssertEqual(DialogLookup expected, DialogLookup actual)
        {
            if (actual == null)
            {
                Assert.Null(expected);
                return;
            }

            Assert.NotNull(expected);
            Assert.Equal(expected.Status, actual.Status);
            Assert.Equal(expected.DialogId, actual.DialogId);
            Assert.Equal(expected.InstanceRef, actual.InstanceRef);
            AssertCollections(expected.Title, actual.Title, AssertEqual);
        }

        /// <summary>
        ///     Assert that two <see cref="DialogLookupLocalization" /> have the same property values.
        /// </summary>
        public static void AssertEqual(DialogLookupLocalization expected, DialogLookupLocalization actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Value, actual.Value);
            Assert.Equal(expected.LanguageCode, actual.LanguageCode);
        }

        /// <summary>
        ///     Assert that two Lists of <see cref="ResourceReference" /> have the same property in the same positions.
        /// </summary>
        /// <param name="expected">An instance with the expected values.</param>
        /// <param name="actual">The instance to verify.</param>
        public static void AssertEqual(List<ResourceReference> expected, List<ResourceReference> actual)
        {
            if (actual == null)
            {
                Assert.Null(expected);
                return;
            }

            for (int i = 0; i < actual.Count; i++)
            {
                Assert.Equal(expected[i].ReferenceType, actual[i].ReferenceType);
                Assert.Equal(expected[i].ReferenceSource, actual[i].ReferenceSource);
                Assert.Equal(expected[i].Reference, actual[i].Reference);
            }
        }

        /// <summary>
        ///     Assert that two Lists of <see cref="ContactPoint" /> have the same property in the same positions.
        /// </summary>
        /// <param name="expected">An instance with the expected values.</param>
        /// <param name="actual">The instance to verify.</param>
        public static void AssertEqual(List<ContactPoint> expected, List<ContactPoint> actual)
        {
            if (actual == null)
            {
                Assert.Null(expected);
                return;
            }

            Assert.NotNull(actual);
            Assert.NotNull(expected);

            for (int i = 0; i < actual.Count; i++)
            {
                Assert.Equal(expected[i].Category, actual[i].Category);
                Assert.Equal(expected[i].Email, actual[i].Email);
                Assert.Equal(expected[i].Telephone, actual[i].Telephone);
                Assert.Equal(expected[i].ContactPage, actual[i].ContactPage);
            }
        }

        /// <summary>
        ///     Assert that two Lists of <see cref="ResourceOwnerFE" /> have the same property in the same positions.
        /// </summary>
        /// <param name="expected">An instance with the expected values.</param>
        /// <param name="actual">The instance to verify.</param>
        public static void AssertEqual(List<ResourceOwnerFE> expected, List<ResourceOwnerFE> actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            for (int i = 0; i < actual.Count; i++)
            {
                Assert.Equal(expected[i].OrganisationName, actual[i].OrganisationName);
                Assert.Equal(expected[i].OrganisationNumber, actual[i].OrganisationNumber);
            }
        }

        /// <summary>
        ///     Assert that two <see cref="ValidationProblemDetails" /> have the same property in the same positions.
        /// </summary>
        /// <param name="expected">An instance with the expected values.</param>
        /// <param name="actual">The instance to verify.</param>
        public static void AssertEqual(ValidationProblemDetails expected, ValidationProblemDetails actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Type, actual.Type);
            Assert.Equal(expected.Title, actual.Title);
            Assert.Equal(expected.Status, actual.Status);

            Assert.Equal(expected.Errors.Keys.Count, actual.Errors.Keys.Count);
            Assert.True(expected.Errors.Keys.All(expectedKey => actual.Errors.ContainsKey(expectedKey)));
            foreach (string expectedKey in expected.Errors.Keys)
            {
                Assert.Equal(actual.Errors[expectedKey], actual.Errors[expectedKey]);
            }
        }

        public static void AssertEqual(AuthorizedParty expected, AuthorizedParty actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.UnitType, actual.UnitType);
            Assert.Equal(expected.OrganizationNumber, actual.OrganizationNumber);
            Assert.Equal(expected.PartyUuid, actual.PartyUuid);
            Assert.Equal(expected.PartyId, actual.PartyId);
            Assert.Equal(expected.OnlyHierarchyElementWithNoAccess, actual.OnlyHierarchyElementWithNoAccess);
            AssertCollections(expected.Subunits, actual.Subunits, AssertEqual);

        }

        public static void AssertEqual(AuthorizedPartyFE expected, AuthorizedPartyFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            // Assert.Equivalent cannot compare the Children property AuthorizedPartyFE redeclares with new
            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.PartyId, actual.PartyId);
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.Type, actual.Type);
            Assert.Equal(expected.UnitType, actual.UnitType);
            Assert.Equal(expected.OrganizationIdentifier, actual.OrganizationIdentifier);
            Assert.Equal(expected.DateOfBirth, actual.DateOfBirth);
            Assert.Equal(expected.IsDeleted, actual.IsDeleted);
            Assert.Equal(expected.OnlyHierarchyElementWithNoAccess, actual.OnlyHierarchyElementWithNoAccess);
            Assert.Equal(expected.AuthorizedResources, actual.AuthorizedResources);
            Assert.Equal(expected.AuthorizedRoles, actual.AuthorizedRoles);
            AssertCollections(expected.Children, actual.Children, AssertEqual);
        }

        public static void AssertEqual(AccessAreaFE expected, AccessAreaFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.Description, actual.Description);
            Assert.Equal(expected.IconUrl, actual.IconUrl);
            AssertCollections(expected.AccessPackages, actual.AccessPackages, AssertEqual);

        }

        public static void AssertEqual(RoleAreaFE expected, RoleAreaFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.Description, actual.Description);
            Assert.Equal(expected.IconUrl, actual.IconUrl);
            AssertCollections(expected.Roles, actual.Roles, AssertEqual);

        }

        public static void AssertEqual(PackagePermissionFE expected, PackagePermissionFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            AssertEqual(expected.Package, actual.Package);
            AssertCollections(expected.Permissions?.ToList(), actual.Permissions?.ToList(), AssertEqual);
        }

        public static void AssertEqual(CompactPackage expected, CompactPackage actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.AreaId, actual.AreaId);
            Assert.Equal(expected.Urn, actual.Urn);
        }

        public static void AssertEqual(PermissionFE expected, PermissionFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            AssertEqual(expected.To, actual.To);
            AssertEqual(expected.From, actual.From);
            AssertEqual(expected.Via, actual.Via);
            AssertEqual(expected.Role, actual.Role);
            AssertEqual(expected.ViaRole, actual.ViaRole);
            AssertEqual(expected.Reason, actual.Reason);
            Assert.Equal(expected.LastModified, actual.LastModified);
            AssertEqual(expected.LastModifiedBy, actual.LastModifiedBy);
        }

        public static void AssertEqual(DelegationInstance expected, DelegationInstance actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.RefId, actual.RefId);
            Assert.Equal(expected.Type?.Id, actual.Type?.Id);
            Assert.Equal(expected.Type?.Name, actual.Type?.Name);
        }


        public static void AssertEqual(PartyFE expected, PartyFE actual)
        {
            Assert.Equivalent(expected, actual, strict: true);
        }

        public static void AssertEqual(Core.Models.Common.Role expected, Core.Models.Common.Role actual)
        {
            Assert.Equal(expected?.Id, actual?.Id);
            Assert.Equal(expected?.Name, actual?.Name);
            Assert.Equal(expected?.Code, actual?.Code);
            Assert.Equal(expected?.Description, actual?.Description);
            Assert.Equal(expected?.Urn, actual?.Urn);
        }

        public static void AssertEqual(CompactRole expected, CompactRole actual)
        {
            Assert.Equal(expected?.Id, actual?.Id);
            Assert.Equal(expected?.Code, actual?.Code);
            Assert.Equal(expected?.Urn, actual?.Urn);
            Assert.Equal(expected?.LegacyUrn, actual?.LegacyUrn);
        }

        public static void AssertEqual(RightAccessFE expected, RightAccessFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            AssertEqual(expected.Right, actual.Right);
            AssertEqual(expected.Reason, actual.Reason);
            AssertCollections(expected.Permissions, actual.Permissions, AssertEqual);
        }

        public static void AssertEqual(RegisteredSystemFE expected, RegisteredSystemFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.SystemId, actual.SystemId);
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.SystemVendorOrgNumber, actual.SystemVendorOrgNumber);
            Assert.Equal(expected.SystemVendorOrgName, actual.SystemVendorOrgName);
        }

        public static void AssertEqual(SystemUserFE expected, SystemUserFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.IntegrationTitle, actual.IntegrationTitle);
            Assert.Equal(expected.System.SystemId, actual.System.SystemId);
            Assert.Equal(expected.System.SystemVendorOrgName, actual.System.SystemVendorOrgName);
            Assert.Equal(expected.System.SystemVendorOrgNumber, actual.System.SystemVendorOrgNumber);
            Assert.Equal(expected.UserType, actual.UserType);
            AssertCollections(expected.Resources, actual.Resources, AssertEqual);
            AssertCollections(expected.AccessPackages, actual.AccessPackages, AssertEqual);
        }

        public static void AssertEqual(RoleAssignment expected, RoleAssignment actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.RoleId, actual.RoleId);
            Assert.Equal(expected.ToId, actual.ToId);
            AssertEqual(expected.Role, actual.Role);
        }

        static void AssertEqual(Altinn.AMUI.Core.Models.Role.Role expected, Altinn.AMUI.Core.Models.Role.Role actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Code, actual.Code);
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.Description, actual.Description);
        }

        public static void AssertEqual(SystemUserRequestFE expected, SystemUserRequestFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.PartyId, actual.PartyId);
            Assert.Equal(expected.PartyUuid, actual.PartyUuid);
            Assert.Equal(expected.RedirectUrl, actual.RedirectUrl);
            Assert.Equal(expected.Status, actual.Status);
            Assert.Equal(expected.Created, actual.Created);
            Assert.Equal(expected.System.SystemId, actual.System.SystemId);
            Assert.Equal(expected.System.SystemVendorOrgName, actual.System.SystemVendorOrgName);
            Assert.Equal(expected.System.SystemVendorOrgNumber, actual.System.SystemVendorOrgNumber);
            AssertCollections(expected.Resources, actual.Resources, AssertEqual);
        }

        public static void AssertEqual(SystemUserChangeRequestFE expected, SystemUserChangeRequestFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.PartyId, actual.PartyId);
            Assert.Equal(expected.PartyUuid, actual.PartyUuid);
            Assert.Equal(expected.RedirectUrl, actual.RedirectUrl);
            Assert.Equal(expected.Status, actual.Status);
            Assert.Equal(expected.System.SystemId, actual.System.SystemId);
            Assert.Equal(expected.System.SystemVendorOrgName, actual.System.SystemVendorOrgName);
            Assert.Equal(expected.System.SystemVendorOrgNumber, actual.System.SystemVendorOrgNumber);
            AssertCollections(expected.RequiredRights, actual.RequiredRights, AssertEqual);
            AssertCollections(expected.UnwantedRights, actual.UnwantedRights, AssertEqual);
            AssertCollections(expected.RequiredAccessPackages, actual.RequiredAccessPackages, AssertEqual);
            AssertCollections(expected.UnwantedAccessPackages, actual.UnwantedAccessPackages, AssertEqual);
        }

        public static void AssertEqual(SystemUserAgentRequestFE expected, SystemUserAgentRequestFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.PartyId, actual.PartyId);
            Assert.Equal(expected.PartyUuid, actual.PartyUuid);
            Assert.Equal(expected.RedirectUrl, actual.RedirectUrl);
            Assert.Equal(expected.Status, actual.Status);
            Assert.Equal(expected.Created, actual.Created);
            Assert.Equal(expected.System.SystemId, actual.System.SystemId);
            Assert.Equal(expected.System.SystemVendorOrgName, actual.System.SystemVendorOrgName);
            Assert.Equal(expected.System.SystemVendorOrgNumber, actual.System.SystemVendorOrgNumber);
        }

        public static void AssertEqual(DelegationCheck expected, DelegationCheck actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);
            Assert.Equal(expected.Result, actual.Result);
            Assert.Equal(expected.Package?.Id, actual.Package?.Id);
            AssertCollections(expected.Reasons, actual.Reasons, AssertEqual);
        }

        public static void AssertEqual(DelegationCheck.Reason expected, DelegationCheck.Reason actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);
            Assert.Equal(expected.Description, actual.Description);
        }

        public static void AssertEqual(CustomerPartyFE expected, CustomerPartyFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.OrgNo, actual.OrgNo);
        }

        public static void AssertEqual(AgentDelegationFE expected, AgentDelegationFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);
            Assert.Equal(expected.CustomerId, actual.CustomerId);
        }

        /// <summary>
        ///     Assert that two <see cref="ConsentRequestFE" /> have the same property in the same positions.
        /// </summary>
        /// <param name="expected">An instance with the expected values.</param>
        /// <param name="actual">The instance to verify.</param>
        public static void AssertEqual(ConsentRequestFE expected, ConsentRequestFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.Title, actual.Title);
            Assert.Equal(expected.Heading, actual.Heading);
            Assert.Equal(expected.ConsentMessage, actual.ConsentMessage);
            Assert.Equal(expected.Expiration, actual.Expiration);
            Assert.Equal(expected.ServiceIntro, actual.ServiceIntro);
            Assert.Equal(expected.HandledBy, actual.HandledBy);
            Assert.Equal(expected.IsPoa, actual.IsPoa);
            Assert.Equal(expected.ValidTo, actual.ValidTo);
            AssertEqual(expected.FromParty, actual.FromParty);
            AssertEqual(expected.ToParty, actual.ToParty);
            AssertEqual(expected.HandledByParty, actual.HandledByParty);
            AssertCollections(expected.Rights, actual.Rights, AssertEqual);
        }

        public static void AssertEqual(ConsentRightFE expected, ConsentRightFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Identifier, actual.Identifier);
            Assert.Equal(expected.Title, actual.Title);
            Assert.Equal(expected.ConsentTextHtml, actual.ConsentTextHtml);
        }

        public static void AssertEqual(ActiveConsentItemFE expected, ActiveConsentItemFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.IsPendingConsent, actual.IsPendingConsent);
            Assert.Equal(expected.IsPoa, actual.IsPoa);
            AssertEqual(expected.ToParty, actual.ToParty);
            AssertEqual(expected.FromParty, actual.FromParty);
        }

        public static void AssertEqual(ConsentLogItemFE expected, ConsentLogItemFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.IsPoa, actual.IsPoa);
            Assert.Equal(expected.ValidTo, actual.ValidTo);
            AssertEqual(expected.ToParty, actual.ToParty);
            AssertEqual(expected.FromParty, actual.FromParty);
            AssertCollections(expected.ConsentRequestEvents, actual.ConsentRequestEvents, AssertEqual);
        }

        public static void AssertEqual(ConsentRequestEventDto expected, ConsentRequestEventDto actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.ConsentEventID, actual.ConsentEventID);
            Assert.Equal(expected.Created, actual.Created);
            Assert.Equal(expected.EventType, actual.EventType);
            Assert.Equal(expected.PerformedBy, actual.PerformedBy);
        }

        public static void AssertEqual(ConsentFE expected, ConsentFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.TitleAccepted, actual.TitleAccepted);
            Assert.Equal(expected.ConsentMessage, actual.ConsentMessage);
            Assert.Equal(expected.Expiration, actual.Expiration);
            Assert.Equal(expected.ServiceIntroAccepted, actual.ServiceIntroAccepted);
            Assert.Equal(expected.HandledBy, actual.HandledBy);
            Assert.Equal(expected.IsPoa, actual.IsPoa);
            Assert.Equal(expected.ValidTo, actual.ValidTo);
            AssertEqual(expected.FromParty, actual.FromParty);
            AssertEqual(expected.ToParty, actual.ToParty);
            AssertEqual(expected.HandledByParty, actual.HandledByParty);
            AssertCollections(expected.ConsentRequestEvents, actual.ConsentRequestEvents, AssertEqual);
            AssertCollections(expected.Rights, actual.Rights, AssertEqual);
        }

        /// <summary>
        ///     Assert that two <see cref="RightCheck" /> have the same property values.
        /// </summary>
        /// <param name="expected">An instance with the expected values.</param>
        /// <param name="actual">The instance to verify.</param>
        public static void AssertEqual(RightCheck expected, RightCheck actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);
            Assert.NotNull(expected.Right);
            Assert.NotNull(actual.Right);

            Assert.Equal(expected.Right.Key, actual.Right.Key);
            Assert.Equal(expected.Right.Name, actual.Right.Name);
            Assert.Equal(expected.Result, actual.Result);
            AssertCollections(expected.ReasonCodes, actual.ReasonCodes, Assert.Equal);
        }

        /// <summary>
        ///     Assert that two <see cref="Right" /> have the same property values.
        /// </summary>
        /// <param name="expected">An instance with the expected values.</param>
        /// <param name="actual">The instance to verify.</param>
        public static void AssertEqual(Altinn.AMUI.Core.Models.SingleRight.Right expected, Altinn.AMUI.Core.Models.SingleRight.Right actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Key, actual.Key);
            Assert.Equal(expected.Name, actual.Name);
        }

        public static void AssertEqual(Reason expected, Reason actual)
        {
            if (expected == null)
            {
                Assert.Null(actual);
                return;
            }

            Assert.NotNull(actual);
            AssertCollections(expected.Items, actual.Items, AssertEqual);
        }

        public static void AssertEqual(ReasonItem expected, ReasonItem actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.Description, actual.Description);
        }

        // The request expected results only hold id, name and type for the parties
        private static void AssertEqualRequestParty(PartyFE expected, PartyFE actual)
        {
            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.Type, actual.Type);
        }

        public static void AssertEqual(RequestFE expected, RequestFE actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            AssertEqualRequestParty(expected.From, actual.From);
            AssertEqualRequestParty(expected.To, actual.To);
            Assert.Equal(expected.ResourceId, actual.ResourceId);
            Assert.Equal(expected.RequestedRightKeys, actual.RequestedRightKeys);
            Assert.Equal(expected.PackageId, actual.PackageId);
            Assert.Equal(expected.Type, actual.Type);
            Assert.Equal(expected.LastUpdated, actual.LastUpdated);
            Assert.Equal(expected.Status, actual.Status);
        }

        public static void AssertEqual(EnrichedResourceRequest expected, EnrichedResourceRequest actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            AssertEqualRequestParty(expected.From, actual.From);
            AssertEqualRequestParty(expected.To, actual.To);
            Assert.Equal(expected.ResourceId, actual.ResourceId);
            Assert.Equal(expected.Type, actual.Type);
            Assert.Equal(expected.Status, actual.Status);
            Assert.Equal(expected.LastUpdated, actual.LastUpdated);
            AssertEqual(expected.Resource, actual.Resource);
        }

        public static void AssertEqual(EnrichedPackageRequest expected, EnrichedPackageRequest actual)
        {
            Assert.NotNull(actual);
            Assert.NotNull(expected);

            Assert.Equal(expected.Id, actual.Id);
            AssertEqualRequestParty(expected.From, actual.From);
            AssertEqualRequestParty(expected.To, actual.To);
            Assert.Equal(expected.PackageId, actual.PackageId);
            Assert.Equal(expected.Type, actual.Type);
            Assert.Equal(expected.Status, actual.Status);
            Assert.Equal(expected.LastUpdated, actual.LastUpdated);
            Assert.NotNull(actual.Package);
            Assert.Equal(expected.Package.Id, actual.Package.Id);
            Assert.Equal(expected.Package.Name, actual.Package.Name);
            Assert.Equal(expected.Package.Urn, actual.Package.Urn);
            AssertCollections(expected.Package.Resources, actual.Package.Resources, AssertEqual);
        }

        private static void AssertEqual(Provider expected, Provider actual)
        {
            if (expected == null)
            {
                Assert.Null(actual);
                return;
            }

            Assert.NotNull(actual);
            Assert.Equal(expected.Name, actual.Name);
        }
    }
}
