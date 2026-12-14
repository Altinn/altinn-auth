using System.Text.Json;
using System.Text.RegularExpressions;
using Altinn.AccessMgmt.PersistenceEF.Constants;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.AccessMgmt.PersistenceEF.Queries;
using Altinn.Authorization.Api.Contracts.AccessManagement.ActivityLog;

namespace Altinn.AccessMgmt.Core.Utils;

/// <summary>
/// The activity log part of the mapper: log entries, filter values and catalog entries to
/// their external contracts.
/// </summary>
public partial class DtoMapper : IDtoMapper
{
    /// <summary>
    /// Maps an activity log entry to its external contract. Party names are the snapshots in
    /// the log, and <c>SourceName</c> is resolved from the static <see cref="SystemEntityConstants"/>
    /// catalog. Role, package and resource names and <c>Text</c> are left null: the service fills
    /// them when the caller asks for enrichment.
    /// </summary>
    public static ActivityLogDto Convert(ActivityLog entry) => new()
    {
        Id = entry.Id,
        Type = entry.Type,
        Subtype = entry.Subtype,
        Trigger = entry.Trigger,
        Status = entry.Status,
        When = entry.When,
        ById = entry.ById,
        ByName = entry.ByName,
        SourceId = entry.SourceId,
        SourceName = ResolveSystemEntityName(entry.SourceId),
        OperationId = entry.OperationId,
        FromId = entry.FromId,
        FromName = entry.FromName,
        FromType = entry.FromType,
        ToId = entry.ToId,
        ToName = entry.ToName,
        ToType = entry.ToType,
        ViaId = entry.ViaId,
        ViaName = entry.ViaName,
        ViaType = entry.ViaType,
        RoleId = entry.RoleId,
        ViaRoleId = entry.ViaRoleId,
        PackageId = entry.PackageId,
        ResourceId = entry.ResourceId,
        InstanceId = entry.InstanceId,
        ItemId = entry.ItemId,
        ParentId = entry.ParentId,
        Details = ParseDetails(entry.Details),
        ActivityTypeId = ActivityTypeConstants.Resolve(entry.Type, entry.Subtype, entry.Trigger, entry.Status)?.Id,
    };

    /// <summary>
    /// Builds the entry as one sentence in the language: the catalog entry's template from
    /// <see cref="ActivityLogTextTemplates"/>, filled with the names already on the entry. Call it
    /// after the role, package and resource names are filled. Placeholders are filled in one pass,
    /// so a name that itself looks like a placeholder is never expanded, and a missing name becomes
    /// a neutral word in the same language. Null when the entry has no catalog entry.
    /// </summary>
    public static string? BuildText(ActivityLogDto entry, string? languageCode)
    {
        if (entry.ActivityTypeId is not { } activityTypeId || ActivityLogTextTemplates.Get(activityTypeId, languageCode) is not { } template)
        {
            return null;
        }

        var unknown = languageCode switch
        {
            "eng" => "unknown",
            "nno" => "ukjend",
            _ => "ukjent",
        };

        return TextPlaceholder().Replace(template, match =>
        {
            var value = match.Groups[1].Value switch
            {
                "from" => entry.FromName,
                "to" => entry.ToName,
                "via" => entry.ViaName,
                "by" => entry.ByName,
                "role" => entry.RoleName,
                "package" => entry.PackageName,
                "resource" => entry.ResourceName,
                _ => match.Value,
            };

            return string.IsNullOrWhiteSpace(value) ? unknown : value;
        });
    }

    /// <summary>
    /// Maps a filter value to its external contract.
    /// </summary>
    public static ActivityLogFilterValueDto ToActivityLogFilterValueDto(ActivityLogFilterValue value) => new()
    {
        Id = value.Id,
        Name = value.Name,
    };

    /// <summary>
    /// Maps an activity type catalog constant to its external contract.
    /// </summary>
    public static ActivityTypeDto ToActivityTypeDto(ConstantDefinition<ActivityType> definition, string? languageCode = null) => new()
    {
        Id = definition.Id,
        Type = definition.Entity.Type,
        Subtype = definition.Entity.Subtype,
        Trigger = definition.Entity.Trigger,
        Status = definition.Entity.Status,
        Name = definition.TranslateField(languageCode, "Name", definition.Entity.Name),
        Description = definition.TranslateField(languageCode, "Description", definition.Entity.Description),
    };

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex TextPlaceholder();

    private static string? ResolveSystemEntityName(Guid? sourceId)
        => sourceId.HasValue && SystemEntityConstants.TryGetById(sourceId.Value, out var definition)
            ? definition.Entity.Name
            : null;

    private static JsonElement? ParseDetails(string? details)
        => string.IsNullOrEmpty(details) ? null : JsonSerializer.Deserialize<JsonElement>(details);
}
