using Altinn.AccessManagement.Core.Errors;
using Altinn.AccessMgmt.Core.Services;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Models;

namespace Altinn.AccessMgmt.Core.Tests.Unit.Services;

/// <summary>
/// Tests for <see cref="RequestService.ValidatePackageRequest"/>. In a request, from is the party asking for the
/// package and to is the party being asked, so the package goes from to to from once approved. These tests lock
/// that direction in: the recipient rule applies to the sender of the request, the giver rule to the party asked.
/// </summary>
[UnitTest]
public class RequestServicePackageValidationTest
{
    private static Entity Organization() => new()
    {
        Id = Guid.CreateVersion7(),
        TypeId = EntityTypeConstants.Organization,
        Type = new EntityType { Id = EntityTypeConstants.Organization, Name = "Organisasjon" },
    };

    private static Entity Person() => new()
    {
        Id = Guid.CreateVersion7(),
        TypeId = EntityTypeConstants.Person,
        Type = new EntityType { Id = EntityTypeConstants.Person, Name = "Person" },
    };

    [Fact]
    public void PersonAsksOrganizationForMainAdministrator_Passes()
    {
        var problem = RequestService.ValidatePackageRequest(
            from: Person(),
            to: Organization(),
            package: PackageConstants.MainAdministrator.Entity.Urn);

        problem.Should().BeNull();
    }

    [Fact]
    public void OrganizationAsksOrganizationForMainAdministrator_FailsAsNotAssignableToRecipient()
    {
        var problem = RequestService.ValidatePackageRequest(
            from: Organization(),
            to: Organization(),
            package: PackageConstants.MainAdministrator.Entity.Urn);

        problem.Should().NotBeNull();
        problem!.Errors.Should().ContainSingle()
            .Which.ErrorCode.Should().Be(ValidationErrors.PackageIsNotAssignableToRecipient.ErrorCode);
    }

    [Fact]
    public void OrganizationAsksPersonForMainAdministrator_FailsAsNotAssignableToRecipient()
    {
        var problem = RequestService.ValidatePackageRequest(
            from: Organization(),
            to: Person(),
            package: PackageConstants.MainAdministrator.Entity.Urn);

        problem.Should().NotBeNull();
        problem!.Errors.Select(e => e.ErrorCode)
            .Should().Contain(ValidationErrors.PackageIsNotAssignableToRecipient.ErrorCode);
    }

    [Fact]
    public void PersonAsksOrganizationForPersonPackage_FailsAsNotAssignable()
    {
        var problem = RequestService.ValidatePackageRequest(
            from: Person(),
            to: Organization(),
            package: PackageConstants.InnbyggerPensjon.Entity.Urn);

        problem.Should().NotBeNull();
        problem!.Errors.Should().ContainSingle()
            .Which.ErrorCode.Should().Be(ValidationErrors.PackageIsNotAssignable.ErrorCode);
    }

    [Fact]
    public void PersonAsksPersonForPersonPackage_Passes()
    {
        var problem = RequestService.ValidatePackageRequest(
            from: Person(),
            to: Person(),
            package: PackageConstants.InnbyggerPensjon.Entity.Urn);

        problem.Should().BeNull();
    }

    [Fact]
    public void PersonAsksOrganizationForOrganizationPackage_Passes()
    {
        var problem = RequestService.ValidatePackageRequest(
            from: Person(),
            to: Organization(),
            package: PackageConstants.Agriculture.Entity.Urn);

        problem.Should().BeNull();
    }

    [Fact]
    public void PersonAsksSelfForPersonPackage_FailsAsSelfRequest()
    {
        var person = Person();

        var problem = RequestService.ValidatePackageRequest(
            from: person,
            to: person,
            package: PackageConstants.InnbyggerPensjon.Entity.Urn);

        problem.Should().NotBeNull();
        problem!.Errors.Should().ContainSingle()
            .Which.ErrorCode.Should().Be(ValidationErrors.RequestFromSelfNotAllowed.ErrorCode);
    }

    [Fact]
    public void OrganizationAsksPersonForOrganizationPackage_FailsAsNotAssignable()
    {
        var problem = RequestService.ValidatePackageRequest(
            from: Organization(),
            to: Person(),
            package: PackageConstants.Agriculture.Entity.Urn);

        problem.Should().NotBeNull();
        problem!.Errors.Should().ContainSingle()
            .Which.ErrorCode.Should().Be(ValidationErrors.PackageIsNotAssignable.ErrorCode);
    }
}
