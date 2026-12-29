using System.Security.Claims;
using Altinn.AccessManagement.Api.Enterprise.Utils;
using Altinn.AccessManagement.Core.Models.Consent;
using Altinn.AccessManagement.Core.Models.ResourceRegistry;
using Altinn.Authorization.Api.Contracts.Register;

namespace Altinn.AccessManagement.Tests.Unit.Utilities;

/// <summary>
/// Pure-logic unit tests for the scope and resource-owner checks in the Enterprise API's
/// <see cref="OrgUtil"/>, which guard consent requests made with altinn:consentrequests.org.
/// </summary>
[UnitTest]
public class EnterpriseOrgUtilTest
{
    private const string OrgScope = "altinn:consentrequests.org";
    private const string OwnerOrgNo = "991825827";
    private const string OtherOrgNo = "810419512";

    // ── HasScope ─────────────────────────────────────────────────────────────
    [Fact]
    public void HasScope_OnlyScope_ReturnsTrue()
    {
        OrgUtil.HasScope(PrincipalWithScope(OrgScope), OrgScope).Should().BeTrue();
    }

    [Fact]
    public void HasScope_AmongOtherScopes_ReturnsTrue()
    {
        OrgUtil.HasScope(PrincipalWithScope($"altinn:consentrequests.write {OrgScope}"), OrgScope).Should().BeTrue();
    }

    [Fact]
    public void HasScope_ScopeMissing_ReturnsFalse()
    {
        OrgUtil.HasScope(PrincipalWithScope("altinn:consentrequests.write"), OrgScope).Should().BeFalse();
    }

    [Fact]
    public void HasScope_ScopeThatOnlyStartsWithIt_ReturnsFalse()
    {
        OrgUtil.HasScope(PrincipalWithScope($"{OrgScope}x"), OrgScope).Should().BeFalse();
    }

    [Fact]
    public void HasScope_NoScopeClaim_ReturnsFalse()
    {
        OrgUtil.HasScope(new ClaimsPrincipal(new ClaimsIdentity()), OrgScope).Should().BeFalse();
    }

    // ── IsResourceOwner ──────────────────────────────────────────────────────
    [Fact]
    public void IsResourceOwner_SameOrganization_ReturnsTrue()
    {
        OrgUtil.IsResourceOwner(Org(OwnerOrgNo), ResourceOwnedBy(OwnerOrgNo)).Should().BeTrue();
    }

    [Fact]
    public void IsResourceOwner_OtherOrganization_ReturnsFalse()
    {
        OrgUtil.IsResourceOwner(Org(OtherOrgNo), ResourceOwnedBy(OwnerOrgNo)).Should().BeFalse();
    }

    [Fact]
    public void IsResourceOwner_NoCompetentAuthority_ReturnsFalse()
    {
        OrgUtil.IsResourceOwner(Org(OwnerOrgNo), new ServiceResource()).Should().BeFalse();
    }

    [Fact]
    public void IsResourceOwner_CompetentAuthorityWithoutOrganization_ReturnsFalse()
    {
        ServiceResource resource = new() { HasCompetentAuthority = new CompetentAuthority { Orgcode = "ttd" } };
        OrgUtil.IsResourceOwner(Org(OwnerOrgNo), resource).Should().BeFalse();
    }

    [Fact]
    public void IsResourceOwner_NoResource_ReturnsFalse()
    {
        OrgUtil.IsResourceOwner(Org(OwnerOrgNo), null).Should().BeFalse();
    }

    [Fact]
    public void IsResourceOwner_PartyIsPerson_ReturnsFalse()
    {
        ConsentPartyUrn person = ConsentPartyUrn.PersonId.Create(PersonIdentifier.Parse("01025161013"));
        OrgUtil.IsResourceOwner(person, ResourceOwnedBy(OwnerOrgNo)).Should().BeFalse();
    }

    private static ClaimsPrincipal PrincipalWithScope(string scope) =>
        new(new ClaimsIdentity([new Claim("scope", scope)], "test"));

    private static ConsentPartyUrn Org(string orgNo) =>
        ConsentPartyUrn.OrganizationId.Create(OrganizationNumber.Parse(orgNo));

    private static ServiceResource ResourceOwnedBy(string orgNo) =>
        new() { HasCompetentAuthority = new CompetentAuthority { Organization = orgNo, Orgcode = "ttd" } };
}
