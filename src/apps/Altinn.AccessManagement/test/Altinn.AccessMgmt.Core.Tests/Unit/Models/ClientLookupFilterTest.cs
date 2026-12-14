using Altinn.AccessManagement.Core.Errors;
using Altinn.AccessMgmt.Core.Models;
using Altinn.Authorization.ProblemDetails;
using ContractsV2 = Altinn.Authorization.Api.Contracts.AccessManagement.V2;

namespace Altinn.AccessMgmt.Core.Tests.Unit.Models;

[UnitTest]
public class ClientLookupFilterTest
{
    private const string OrganizationNumber = "910448471";

    private const string PersonIdentifier = "02056260016";

    private static readonly Guid PartyUuid = Guid.Parse("17edfbcd-34e0-4ce4-9f90-eff3747c1234");

    [Fact]
    public void TryCreate_WithEveryIdentifierType_GroupsValuesByType()
    {
        ValidationProblemBuilder errors = default;

        var created = ClientLookupFilter.TryCreate(
            [
                $"urn:altinn:party:uuid:{PartyUuid}",
                $"urn:altinn:organization:identifier-no:{OrganizationNumber}",
                $"urn:altinn:person:identifier-no:{PersonIdentifier}",
            ],
            ref errors,
            out var filter);

        Assert.True(created);
        Assert.False(errors.TryBuild(out _));
        Assert.Equal([PartyUuid], filter!.PartyUuids);
        Assert.Equal([OrganizationNumber], filter.OrganizationIdentifiers);
        Assert.Equal([PersonIdentifier], filter.PersonIdentifiers);
    }

    [Fact]
    public void TryCreate_WithRepeatedIdentifier_KeepsItOnce()
    {
        ValidationProblemBuilder errors = default;
        var urn = $"urn:altinn:organization:identifier-no:{OrganizationNumber}";

        var created = ClientLookupFilter.TryCreate([urn, urn], ref errors, out var filter);

        Assert.True(created);
        Assert.Equal([OrganizationNumber], filter!.OrganizationIdentifiers);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TryCreate_WithoutClients_ReportsEmptyList(bool listIsNull)
    {
        ValidationProblemBuilder errors = default;

        var created = ClientLookupFilter.TryCreate(listIsNull ? null : [], ref errors, out var filter);

        Assert.False(created);
        Assert.Null(filter);
        Assert.True(errors.TryBuild(out var problem));
        var error = Assert.Single(problem.Errors);
        Assert.Equal(ValidationErrors.EmptyList.ErrorCode, error.ErrorCode);
        Assert.Equal(["/clients"], error.Paths);
    }

    [Fact]
    public void TryCreate_WithMoreThanTheMaximum_ReportsTooManyValues()
    {
        ValidationProblemBuilder errors = default;
        var clients = Enumerable.Repeat($"urn:altinn:party:uuid:{PartyUuid}", ContractsV2.ClientLookupInputDto.MaxClients + 1).ToList();

        var created = ClientLookupFilter.TryCreate(clients, ref errors, out _);

        Assert.False(created);
        Assert.True(errors.TryBuild(out var problem));
        var error = Assert.Single(problem.Errors);
        Assert.Equal(ValidationErrors.TooManyValues.ErrorCode, error.ErrorCode);
    }

    [Fact]
    public void TryCreate_WithExactlyTheMaximum_IsValid()
    {
        ValidationProblemBuilder errors = default;
        var clients = Enumerable.Repeat($"urn:altinn:party:uuid:{PartyUuid}", ContractsV2.ClientLookupInputDto.MaxClients).ToList();

        Assert.True(ClientLookupFilter.TryCreate(clients, ref errors, out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-urn")]
    [InlineData("urn:altinn:party:uuid:not-a-uuid")]
    [InlineData("urn:altinn:organization:identifier-no:12345")]
    [InlineData("urn:altinn:organization:identifier-no:91044847A")]
    [InlineData("urn:altinn:person:identifier-no:12345678901")]
    [InlineData("urn:altinn:person:identifier-no:0205626001")]
    [InlineData("urn:altinn:person:uuid:17edfbcd-34e0-4ce4-9f90-eff3747c1234")]
    [InlineData("urn:altinn:organization:uuid:17edfbcd-34e0-4ce4-9f90-eff3747c1234")]
    [InlineData("urn:altinn:systemuser:uuid:17edfbcd-34e0-4ce4-9f90-eff3747c1234")]
    [InlineData("urn:altinn:partyid:50001337")]
    public void TryCreate_WithInvalidUrn_ReportsItsPositionWithoutTheValue(string? invalidUrn)
    {
        ValidationProblemBuilder errors = default;

        var created = ClientLookupFilter.TryCreate(
            [$"urn:altinn:party:uuid:{PartyUuid}", invalidUrn, "also-invalid"],
            ref errors,
            out var filter);

        Assert.False(created);
        Assert.Null(filter);
        Assert.True(errors.TryBuild(out var problem));
        Assert.Equal(2, problem.Errors.Length);
        Assert.All(problem.Errors, e => Assert.Equal(ValidationErrors.InvalidPartyUrn.ErrorCode, e.ErrorCode));
        Assert.Equal(["/clients[1]"], problem.Errors[0].Paths);
        Assert.Equal(["/clients[2]"], problem.Errors[1].Paths);

        if (!string.IsNullOrEmpty(invalidUrn))
        {
            var text = System.Text.Json.JsonSerializer.Serialize(problem.ToProblemDetails());
            Assert.DoesNotContain(invalidUrn, text);
            Assert.DoesNotContain(invalidUrn[(invalidUrn.LastIndexOf(':') + 1)..], text);
        }
    }
}
