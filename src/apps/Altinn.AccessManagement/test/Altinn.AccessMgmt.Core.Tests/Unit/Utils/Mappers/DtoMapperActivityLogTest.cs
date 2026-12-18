using System.Text.RegularExpressions;
using Altinn.AccessMgmt.Core.Utils;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.Authorization.Api.Contracts.AccessManagement.ActivityLog;
using Altinn.Authorization.Api.Contracts.AccessManagement.Request;

namespace Altinn.AccessMgmt.Core.Tests.Unit.Utils.Mappers;

/// <summary>
/// Pure-logic unit tests for the activity log mapping: <see cref="DtoMapper.Convert(ActivityLog)"/>,
/// the entry text <see cref="DtoMapper.BuildText(ActivityLogDto, string)"/> builds from an enriched
/// entry, and the templates in <see cref="ActivityLogTextTemplates"/>.
/// </summary>
[UnitTest]
public partial class DtoMapperActivityLogTest
{
    private static readonly string[] KnownPlaceholders = ["from", "to", "via", "by", "role", "package", "resource"];

    private static readonly string[] Languages = ["nob", "nno", "eng"];

    private static ActivityLog MakeEntry(ActivityLogType type, ActivityLogSubtype? subtype, ActivityLogTrigger trigger, RequestStatusV2? status = null) => new()
    {
        Id = Guid.NewGuid(),
        Type = type,
        Subtype = subtype,
        Trigger = trigger,
        Status = status,
        When = DateTimeOffset.UtcNow,
        FromId = Guid.NewGuid(),
        FromName = "ACME AS",
        ToId = Guid.NewGuid(),
        ToName = "OLA NORMANN",
        ViaId = Guid.NewGuid(),
        ViaName = "REGNSKAP AS",
        ById = Guid.NewGuid(),
        ByName = "KARI JOHNSEN",
        RoleId = Guid.NewGuid(),
        PackageId = Guid.NewGuid(),
        ResourceId = Guid.NewGuid(),
        ItemId = Guid.NewGuid(),
    };

    // What the service does when it enriches: Convert, then the looked-up names.
    private static ActivityLogDto Enriched(ActivityLog entry)
    {
        var dto = DtoMapper.Convert(entry);
        dto.RoleName = "Rettighetshaver";
        dto.PackageName = "Toll";
        dto.ResourceName = "Tollskjema";
        return dto;
    }

    // ── Convert(ActivityLog) ───────────────────────────────────────────────────
    [Fact]
    public void Convert_ServesIdsAndPartyNames_LeavesObjectNamesAndTextNull()
    {
        var entry = MakeEntry(ActivityLogType.Assignment, ActivityLogSubtype.Resource, ActivityLogTrigger.Created);

        var dto = DtoMapper.Convert(entry);

        dto.ActivityTypeId.Should().Be(ActivityTypeConstants.AssignmentResourceCreated.Id);
        dto.RoleId.Should().Be(entry.RoleId);
        dto.PackageId.Should().Be(entry.PackageId);
        dto.ResourceId.Should().Be(entry.ResourceId);
        dto.FromName.Should().Be("ACME AS");
        dto.ToName.Should().Be("OLA NORMANN");
        dto.ByName.Should().Be("KARI JOHNSEN");
        dto.RoleName.Should().BeNull();
        dto.ViaRoleName.Should().BeNull();
        dto.PackageName.Should().BeNull();
        dto.ResourceName.Should().BeNull();
        dto.Text.Should().BeNull();
    }

    // ── BuildText(ActivityLogDto, languageCode) ────────────────────────────────
    [Theory]
    [InlineData(null, "OLA NORMANN fikk enkelttjenesten «Tollskjema» hos ACME AS tildelt av KARI JOHNSEN")]
    [InlineData("nno", "OLA NORMANN fekk enkelttenesta «Tollskjema» hos ACME AS tildelt av KARI JOHNSEN")]
    [InlineData("eng", "OLA NORMANN was granted the single service “Tollskjema” at ACME AS by KARI JOHNSEN")]
    public void BuildText_RendersTextInRequestedLanguage(string? languageCode, string expected)
    {
        var dto = Enriched(MakeEntry(ActivityLogType.Assignment, ActivityLogSubtype.Resource, ActivityLogTrigger.Created));

        DtoMapper.BuildText(dto, languageCode).Should().Be(expected);
    }

    [Theory]
    [InlineData(null, "OLA NORMANN fikk enkelttjenesten «ukjent» hos ACME AS tildelt av ukjent")]
    [InlineData("nno", "OLA NORMANN fekk enkelttenesta «ukjend» hos ACME AS tildelt av ukjend")]
    [InlineData("eng", "OLA NORMANN was granted the single service “unknown” at ACME AS by unknown")]
    public void BuildText_MissingName_UsesNeutralWord(string? languageCode, string expected)
    {
        var dto = Enriched(MakeEntry(ActivityLogType.Assignment, ActivityLogSubtype.Resource, ActivityLogTrigger.Created));
        dto.ByName = null;
        dto.ResourceName = null;

        DtoMapper.BuildText(dto, languageCode).Should().Be(expected);
    }

    [Fact]
    public void BuildText_StatusSpecificTemplateBeatsFallback()
    {
        var dto = Enriched(MakeEntry(ActivityLogType.Request, ActivityLogSubtype.Package, ActivityLogTrigger.Updated, RequestStatusV2.Approved));

        dto.ActivityTypeId.Should().Be(ActivityTypeConstants.RequestPackageUpdatedApproved.Id);
        DtoMapper.BuildText(dto, null).Should().StartWith("KARI JOHNSEN godkjente forespørselen om tilgangspakken «Toll»");
    }

    // A request runs the other way from the assignment it asks for: from is the requester, the party
    // that would get the access, and to is the party asked (RequestService.CreatePackageRequest).
    [Theory]
    [InlineData(null, "OLA NORMANN sendte en forespørsel om tilgangspakken «Toll» for OLA NORMANN hos ACME AS")]
    [InlineData("nno", "OLA NORMANN sende ein førespurnad om tilgangspakken «Toll» for OLA NORMANN hos ACME AS")]
    [InlineData("eng", "OLA NORMANN sent a request for the access package “Toll” for OLA NORMANN at ACME AS")]
    public void BuildText_Request_NamesRequesterAsForAndPartyAskedAsAt(string? languageCode, string expected)
    {
        var entry = MakeEntry(ActivityLogType.Request, ActivityLogSubtype.Package, ActivityLogTrigger.Created, RequestStatusV2.Pending);
        entry.FromName = "OLA NORMANN";
        entry.ToName = "ACME AS";
        entry.ByName = "OLA NORMANN";
        var dto = Enriched(entry);

        dto.ActivityTypeId.Should().Be(ActivityTypeConstants.RequestPackageCreatedPending.Id);
        DtoMapper.BuildText(dto, languageCode).Should().Be(expected);
    }

    [Fact]
    public void BuildText_NameLookingLikePlaceholder_IsNotExpanded()
    {
        var dto = Enriched(MakeEntry(ActivityLogType.Assignment, ActivityLogSubtype.Resource, ActivityLogTrigger.Created));
        dto.ToName = "{from}";

        DtoMapper.BuildText(dto, null).Should().StartWith("{from} fikk enkelttjenesten");
    }

    [Fact]
    public void BuildText_EventWithoutCatalogEntry_IsNull()
    {
        var dto = Enriched(MakeEntry(ActivityLogType.Assignment, null, ActivityLogTrigger.Updated));

        dto.ActivityTypeId.Should().BeNull();
        DtoMapper.BuildText(dto, null).Should().BeNull();
    }

    // ── Templates ──────────────────────────────────────────────────────────────
    public static TheoryData<Guid> CatalogEntries()
        => new(ActivityTypeConstants.AllEntities().Select(d => d.Id));

    [Fact]
    public void Templates_ExistOnlyForCatalogEntries()
    {
        ActivityLogTextTemplates.ActivityTypeIds.Should().BeEquivalentTo(ActivityTypeConstants.AllEntities().Select(d => d.Id));
    }

    [Theory]
    [MemberData(nameof(CatalogEntries))]
    public void Templates_EveryCatalogEntryHasTextInAllLanguages(Guid id)
    {
        foreach (var language in Languages)
        {
            ActivityLogTextTemplates.Get(id, language).Should().NotBeNullOrWhiteSpace(because: $"{language} needs a template");
        }
    }

    [Theory]
    [MemberData(nameof(CatalogEntries))]
    public void Templates_UseTheSameKnownPlaceholdersInAllLanguages(Guid id)
    {
        var bokmal = Placeholders(ActivityLogTextTemplates.Get(id, "nob")!);
        bokmal.Should().BeSubsetOf(KnownPlaceholders);
        Placeholders(ActivityLogTextTemplates.Get(id, "nno")!).Should().BeEquivalentTo(bokmal);
        Placeholders(ActivityLogTextTemplates.Get(id, "eng")!).Should().BeEquivalentTo(bokmal);
    }

    [Theory]
    [MemberData(nameof(CatalogEntries))]
    public void Templates_OnlyNameWhatTheEventCarries(Guid id)
    {
        ActivityTypeConstants.TryGetById(id, out var definition).Should().BeTrue();
        var entity = definition!.Entity;
        var placeholders = Placeholders(ActivityLogTextTemplates.Get(id, "nob")!);

        if (placeholders.Contains("via"))
        {
            entity.Type.Should().Be(ActivityLogType.Delegation);
        }

        if (placeholders.Contains("package"))
        {
            entity.Subtype.Should().Be(ActivityLogSubtype.Package);
        }

        if (placeholders.Contains("resource"))
        {
            entity.Subtype.Should().BeOneOf(ActivityLogSubtype.Resource, ActivityLogSubtype.Instance);
        }
    }

    [Theory]
    [MemberData(nameof(CatalogEntries))]
    public void Templates_RenderedTextLeavesNoPlaceholders(Guid id)
    {
        ActivityTypeConstants.TryGetById(id, out var definition).Should().BeTrue();
        var entity = definition!.Entity;
        var dto = Enriched(MakeEntry(entity.Type, entity.Subtype, entity.Trigger, entity.Status));

        dto.ActivityTypeId.Should().Be(id);
        foreach (var language in Languages)
        {
            DtoMapper.BuildText(dto, language).Should().NotContainAny("{", "}");
        }
    }

    private static List<string> Placeholders(string template)
        => Placeholder().Matches(template).Select(m => m.Groups[1].Value).ToList();

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Placeholder();
}
