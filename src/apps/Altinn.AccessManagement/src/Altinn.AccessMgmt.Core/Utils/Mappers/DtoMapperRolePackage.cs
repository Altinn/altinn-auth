using System.Diagnostics.CodeAnalysis;
using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.Authorization.Api.Contracts.AccessManagement;

namespace Altinn.AccessMgmt.Core.Utils;

/// <content>
/// Maps EF entities to API DTOs.
/// </content>
public partial class DtoMapper : IDtoMapper
{
    /// <summary>Convert Package to PackageDto.</summary>
    [return: NotNullIfNotNull(nameof(obj))]
    public static PackageDto? Convert(Package? obj) =>
        obj is null
            ? null
            : new PackageDto
            {
                Id = obj.Id,
                Name = obj.Name,
                Urn = obj.Urn,
                Description = obj.Description,
                IsDelegable = obj.IsDelegable,
                IsAssignable = obj.IsAssignable,
                IsResourcePolicyAvailable = obj.IsAvailableForServiceOwners,
                Area = obj.Area is not null ? Convert(obj.Area) : null,
                Type = obj.EntityType is not null ? Convert(obj.EntityType) : null
            };

    /// <summary>Convert Package (with Area and Resources) to PackageDto.</summary>
    [return: NotNullIfNotNull(nameof(obj))]
    public static PackageDto? Convert(Package? obj, Area? area, IEnumerable<Resource>? resources) =>
        obj is null
            ? null
            : new PackageDto
            {
                Id = obj.Id,
                Name = obj.Name,
                Urn = obj.Urn,
                Description = obj.Description,
                IsDelegable = obj.IsDelegable,
                IsAssignable = obj.IsAssignable,
                IsResourcePolicyAvailable = obj.IsAvailableForServiceOwners,
                Area = Convert(area),
                Type = Convert(obj.EntityType),
                Resources = resources?.Select(r => Convert(r)!).ToList() ?? new()
            };

    /// <summary>Convert RolePackage to RolePackageDto.</summary>
    [return: NotNullIfNotNull(nameof(obj))]
    public static RolePackageDto? Convert(RolePackage? obj) =>
        obj is null
            ? null
            : new RolePackageDto
            {
                Id = obj.Id,
                Role = Convert(obj.Role),
                Package = Convert(obj.Package),
                EntityVariant = Convert(obj.EntityVariant),
                HasAccess = obj.HasAccess,
                CanDelegate = obj.CanDelegate
            };

    /// <summary>Convert Role to RoleDto.</summary>
    [return: NotNullIfNotNull(nameof(obj))]
    public static RoleDto? Convert(Role? obj) =>
        obj is null
            ? null
            : new RoleDto
            {
                Id = obj.Id,
                Name = obj.Name,
                Description = obj.Description,
                Code = obj.Code,
                IsKeyRole = obj.IsKeyRole,
                Urn = obj.Urn,
                Provider = Convert(obj.Provider),
                LegacyRoleCode = obj.LegacyCode,
                LegacyUrn = obj.LegacyUrn,
                IsResourcePolicyAvailable = obj.IsAvailableForServiceOwners
            };

    /// <summary>Convert Role to RoleDto including revocable information.</summary>
    [return: NotNullIfNotNull(nameof(obj))]
    public static RoleDto? Convert(Role? obj, bool revocable)
    {
        RoleDto? dto = Convert(obj);
        if (dto is null)
        {
            return null;
        }

        dto.IsRevocable = revocable;
        return dto;
    }

    /// <summary>Convert AreaGroup to AreaGroupDto.</summary>
    [return: NotNullIfNotNull(nameof(areaGroup))]
    public static AreaGroupDto? Convert(AreaGroup? areaGroup) =>
        areaGroup is null
            ? null
            : new AreaGroupDto
            {
                Id = areaGroup.Id,
                Name = areaGroup.Name,
                Description = areaGroup.Description,
                Type = areaGroup.EntityType.Name,
                Urn = areaGroup.Urn,
                Areas = new List<AreaDto>()
            };

    /// <summary>Convert AreaGroup with Areas to AreaGroupDto.</summary>
    [return: NotNullIfNotNull(nameof(areaGroup))]
    public static AreaGroupDto? Convert(AreaGroup? areaGroup, List<Area>? areas) =>
        areaGroup is null
            ? null
            : new AreaGroupDto
            {
                Id = areaGroup.Id,
                Name = areaGroup.Name,
                Description = areaGroup.Description,
                Type = areaGroup.EntityType.Name,
                Urn = areaGroup.Urn,
                Areas = areas?.Select(a => Convert(a)!).ToList() ?? new()
            };

    /// <summary>Convert Area to AreaDto.</summary>
    [return: NotNullIfNotNull(nameof(area))]
    public static AreaDto? Convert(Area? area) =>
        area is null
            ? null
            : new AreaDto
            {
                Id = area.Id,
                Name = area.Name,
                Urn = area.Urn,
                Description = area.Description,
                IconUrl = area.IconUrl,
                Packages = new List<PackageDto>()
            };

    /// <summary>Convert Area with Packages to AreaDto.</summary>
    [return: NotNullIfNotNull(nameof(area))]
    public static AreaDto? Convert(Area? area, List<Package>? packages) =>
        area is null
            ? null
            : new AreaDto
            {
                Id = area.Id,
                Name = area.Name,
                Urn = area.Urn,
                Description = area.Description,
                IconUrl = area.IconUrl,
                Packages = packages?.Select(p => Convert(p)!).ToList() ?? new()
            };

    /// <summary>Convert EntityVariant to EntityVariantDto.</summary>
    [return: NotNullIfNotNull(nameof(entityVariant))]
    public static EntityVariantDto? Convert(EntityVariant? entityVariant) =>
        entityVariant is null
            ? null
            : new EntityVariantDto
            {
                Id = entityVariant.Id,
                Name = entityVariant.Name,
                Description = entityVariant.Description,
                TypeId = entityVariant.TypeId,
                Type = Convert(entityVariant.Type)
            };

    /// <summary>Convert EntityVariant to VariantDto.</summary>
    [return: NotNullIfNotNull(nameof(entityVariant))]
    public static SubTypeDto? ConvertFlat(EntityVariant? entityVariant) =>
        entityVariant is null
            ? null
            : new SubTypeDto
            {
                Id = entityVariant.Id,
                Name = entityVariant.Name,
                Description = entityVariant.Description,
                TypeId = entityVariant.TypeId,
                Type = Convert(entityVariant.Type)
            };

    /// <summary>Convert EntityType to EntityTypeDto.</summary>
    [return: NotNullIfNotNull(nameof(entityType))]
    public static TypeDto? Convert(EntityType? entityType) =>
        entityType is null
            ? null
            : new TypeDto
            {
                Id = entityType.Id,
                ProviderId = entityType.ProviderId,
                Name = entityType.Name,
                Provider = Convert(entityType.Provider)
            };

    /// <summary>Convert Provider to ProviderDto.</summary>
    [return: NotNullIfNotNull(nameof(provider))]
    public static ProviderDto? Convert(Provider? provider) =>
        provider is null
            ? null
            : new ProviderDto
            {
                Id = provider.Id,
                Name = provider.Name,
                RefId = provider.RefId,
                LogoUrl = provider.LogoUrl,
                Code = provider.Code,
                TypeId = provider.TypeId,
                Type = Convert(provider.Type)
            };

    /// <summary>Convert ProviderType to ProviderTypeDto.</summary>
    [return: NotNullIfNotNull(nameof(providerType))]
    public static ProviderTypeDto? Convert(ProviderType? providerType) =>
        providerType is null
            ? null
            : new ProviderTypeDto
            {
                Id = providerType.Id,
                Name = providerType.Name
            };

    /// <summary>Convert ResourceType to ResourceTypeDto.</summary>
    [return: NotNullIfNotNull(nameof(resourceType))]
    public static ResourceTypeDto? Convert(ResourceType? resourceType) =>
        resourceType is null
            ? null
            : new ResourceTypeDto
            {
                Id = resourceType.Id,
                Name = resourceType.Name
            };

    /// <summary>Convert Resource to ResourceDto.</summary>
    [return: NotNullIfNotNull(nameof(resource))]
    public static ResourceDto? Convert(Resource? resource) =>
        resource is null
            ? null
            : new ResourceDto
            {
                Id = resource.Id,
                Name = resource.Name,
                Description = resource.Description,
                RightDescription = resource.RightDescription,
                TypeId = resource.TypeId,
                Type = Convert(resource.Type),
                ProviderId = resource.ProviderId,
                Provider = Convert(resource.Provider),
                RefId = resource.RefId,
                Delegable = resource.Delegable,
                AccessListMode = resource.AccessListMode
            };
}
