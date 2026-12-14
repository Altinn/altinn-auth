using Altinn.AccessMgmt.PersistenceEF.Models;
using Altinn.AccessMgmt.PersistenceEF.Queries.Connection.Models;
using Altinn.Authorization.Api.Contracts.AccessManagement;

namespace Altinn.AccessMgmt.Core.Utils;

/// <inheritdoc/>
public partial class DtoMapper : IDtoMapper
{
    public static List<ConnectionDto> ConvertToOthers(IEnumerable<ConnectionQueryExtendedRecord> connections, bool getSingle = false)
    {
        SortedDictionary<Guid, List<ConnectionQueryExtendedRecord>> viaDict = [];
        foreach (var connection in connections)
        {
            if (connection.ViaId != null && (connection.Reason == ConnectionReason.KeyRole || connection.Reason == ConnectionReason.Delegation))
            {
                if (!viaDict.ContainsKey(connection.ViaId.Value))
                {
                    viaDict[connection.ViaId.Value] = [];
                }

                viaDict[connection.ViaId.Value].Add(connection);
            }
        }

        var result = connections.Where(t => getSingle || (t.Reason != ConnectionReason.KeyRole && t.Reason != ConnectionReason.Delegation)).GroupBy(res => res.ToId).Select(c =>
        {
            var connection = c.First();
            var subconnections = viaDict.ContainsKey(connection.ToId) ? viaDict[connection.ToId] : Enumerable.Empty<ConnectionQueryExtendedRecord>();
            return new ConnectionDto()
            {
                Party = Convert(connection.To),
                Roles = [.. c.Where(c => c.AssignmentId.HasValue).Select(c => ConvertCompactRole(c.Role)).Where(ro => ro is not null).DistinctBy(t => t.Id)],
                Resources = [.. c.SelectMany(c => c.Resources).Select(r => Convert(r)).Where(re => re is not null).DistinctBy(t => t.Id)],
                Packages = [.. c.SelectMany(c => c.Packages).Select(p => Convert(p)).Where(pa => pa is not null).DistinctBy(t => t.Id)],
                Instances = [.. c.SelectMany(c => c.Instances).Select(i => Convert(i)).Where(i => i is not null).DistinctBy(t => (t.ResourceRefId, t.InstanceId))],
                Connections = ConvertSubConnectionsToOthers(subconnections),
            };
        });

        return result.ToList();
    }

    public static List<ConnectionDto> ConvertFromOthers(IEnumerable<ConnectionQueryExtendedRecord> connections, bool getSingle = false)
    {
        SortedDictionary<Guid, List<ConnectionQueryExtendedRecord>> viaDict = [];
        foreach (var connection in connections)
        {
            if (connection.ViaId != null && connection.Reason == ConnectionReason.Hierarchy)
            {
                if (!viaDict.ContainsKey(connection.ViaId.Value))
                {
                    viaDict[connection.ViaId.Value] = [];
                }

                viaDict[connection.ViaId.Value].Add(connection);
            }
        }

        var result = connections.Where(t => getSingle || (t.Reason != ConnectionReason.Hierarchy)).GroupBy(res => res.FromId).Select(c =>
        {
            var connection = c.First();
            var subconnections = viaDict.ContainsKey(connection.FromId) ? viaDict[connection.FromId] : Enumerable.Empty<ConnectionQueryExtendedRecord>();
            return new ConnectionDto()
            {
                Party = Convert(connection.From),
                Roles = [.. c.Where(c => c.AssignmentId.HasValue).Select(c => ConvertCompactRole(c.Role)).Where(ro => ro is not null).DistinctBy(t => t.Id)],
                Resources = [.. c.SelectMany(c => c.Resources).Select(r => Convert(r)).Where(re => re is not null).DistinctBy(t => t.Id)],
                Packages = [.. c.SelectMany(c => c.Packages).Select(p => Convert(p)).Where(pa => pa is not null).DistinctBy(t => t.Id)],
                Instances = [.. c.SelectMany(c => c.Instances).Select(i => Convert(i)).Where(i => i is not null).DistinctBy(t => (t.ResourceRefId, t.InstanceId))],
                Connections = ConvertSubConnectionsFromOthers(subconnections),
            };
        });

        return result.ToList();
    }

    /// <summary>
    /// Groups the connections per package or resource, with one permission per connection.
    /// </summary>
    /// <param name="res">The connection records.</param>
    /// <param name="performers">Entities that made changes, by id. <c>null</c> leaves <c>LastModifiedBy</c> empty.</param>
    public static List<PackagePermissionDto> ConvertPackages(IEnumerable<ConnectionQueryExtendedRecord> res, IReadOnlyDictionary<Guid, Entity>? performers = null)
    {
        var records = res.ToList();

        return records
            .SelectMany(r => r.Packages)
            .DistinctBy(p => p.Id)
            .Select(pkg => new PackagePermissionDto
            {
                Package = ConvertCompactPackage(pkg),
                Permissions = records
                    .Where(r => r.Packages.Any(p => p.Id == pkg.Id))
                    .Select(r => ConvertToPermission(r, r.PackageChangeInfo?.GetValueOrDefault(pkg.Id), performers))
            })
            .ToList();
    }

    public static List<ResourcePermissionDto> ConvertResources(IEnumerable<AssignmentResource> res)
    {
        return res
        .GroupBy(t => t.Resource)
        .Select(g => new ResourcePermissionDto
        {
            Resource = Convert(g.Key),
            Permissions = g.Select(t => ConvertToPermission(t.Assignment))
        })
        .ToList();
    }

    /// <summary>
    /// Groups the connections per package or resource, with one permission per connection.
    /// </summary>
    /// <param name="res">The connection records.</param>
    /// <param name="performers">Entities that made changes, by id. <c>null</c> leaves <c>LastModifiedBy</c> empty.</param>
    public static List<ResourcePermissionDto> ConvertResources(IEnumerable<ConnectionQueryExtendedRecord> res, IReadOnlyDictionary<Guid, Entity>? performers = null)
    {
        var records = res.ToList();

        var resources = records
            .SelectMany(r => r.Resources)
            .DistinctBy(p => p.Id)
            .Select(res => new ResourcePermissionDto
            {
                Resource = Convert(res),
                Permissions = records
                    .Where(r => r.Resources.Any(p => p.Id == res.Id))
                    .Select(r => ConvertToPermission(r, r.Resources.Where(p => p.Id == res.Id).Select(p => p.ChangeInfo).FirstOrDefault(c => c is not null), performers))
            })
            .ToList();

        resources.AddRange(records
            .SelectMany(t => t.Packages)
            .SelectMany(p => p.Resources)
            .DistinctBy(r => r.Id)
            .Select(res => new ResourcePermissionDto
            {
                Resource = Convert(res),
                Permissions = records
                    .Where(r => r.Resources.Any(p => p.Id == res.Id))
                    .Select(ConvertToPermission)
            }));

        return resources;
    }

    public static List<ConnectionDto> ConvertSubConnectionsFromOthers(IEnumerable<ConnectionQueryExtendedRecord> res)
    {
        var result = res.GroupBy(res => res.FromId).Select(c =>
        {
            var connection = c.First();
            return new ConnectionDto()
            {
                Party = Convert(connection.From),
                ViaRoles = res
                    .Where(t => t.FromId == connection.FromId)
                    .Select(t => ConvertCompactRole(t.ViaRole))
                    .Where(vr => vr is not null)
                    .DistinctBy(t => t.Id)
                    .OrderBy(t => t.Code, StringComparer.Ordinal)
                    .ToList(),
                Roles = res
                    .Where(t => t.AssignmentId.HasValue && t.FromId == connection.FromId)
                    .Select(t => ConvertCompactRole(t.Role))
                    .Where(ro => ro is not null)
                    .DistinctBy(t => t.Id).ToList(),
                Packages = res
                    .Where(t => t.FromId == connection.FromId && t.Packages != null)
                    .SelectMany(t => t.Packages)
                    .Select(p => Convert(p))
                    .Where(pa => pa is not null)
                    .DistinctBy(t => t.Id)
                    .ToList(),
                Resources = res
                    .Where(t => t.FromId == connection.FromId && t.Resources != null)
                    .SelectMany(t => t.Resources)
                    .Select(r => Convert(r))
                    .Where(re => re is not null)
                    .DistinctBy(t => t.Id)
                    .ToList(),
                Instances = res
                    .Where(t => t.FromId == connection.FromId && t.Instances != null)
                    .SelectMany(t => t.Instances)
                    .Select(i => Convert(i))
                    .Where(i => i is not null)
                    .DistinctBy(t => (t.ResourceRefId, t.InstanceId))
                    .ToList(),

                Connections = new()
            };
        });

        return result.ToList();
    }

    public static List<ConnectionDto> ConvertSubConnectionsToOthers(IEnumerable<ConnectionQueryExtendedRecord> res)
    {
        // Defensive: handle null input
        res ??= Enumerable.Empty<ConnectionQueryExtendedRecord>();

        var result = res.GroupBy(res => res.ToId).Select(c =>
        {
            var connection = c.First();
            return new ConnectionDto()
            {
                Party = Convert(connection.To),
                ViaRoles = res
                    .Where(t => t.ToId == connection.ToId)
                    .Select(t => ConvertCompactRole(t.ViaRole))
                    .Where(vr => vr is not null)
                    .DistinctBy(t => t.Id)
                    .OrderBy(t => t.Code, StringComparer.Ordinal)
                    .ToList(),
                Roles = res
                    .Where(t => t.AssignmentId.HasValue && t.ToId == connection.ToId && t.Role != null)
                    .Select(t => ConvertCompactRole(t.Role))
                    .Where(r => r is not null)
                    .DistinctBy(t => t.Id)
                    .ToList(),
                Packages = res
                    .Where(t => t.ToId == connection.ToId && t.Packages != null)
                    .SelectMany(t => t.Packages)
                    .Select(p => Convert(p))
                    .Where(p => p is not null)
                    .DistinctBy(t => t.Id)
                    .ToList(),
                Resources = res
                    .Where(t => t.ToId == connection.ToId && t.Resources != null)
                    .SelectMany(t => t.Resources)
                    .Select(r => Convert(r))
                    .Where(r => r is not null)
                    .DistinctBy(t => t.Id)
                    .ToList(),
                Instances = res
                    .Where(t => t.ToId == connection.ToId && t.Instances != null)
                    .SelectMany(t => t.Instances)
                    .Select(i => Convert(i))
                    .Where(i => i is not null)
                    .DistinctBy(t => (t.ResourceRefId, t.InstanceId))
                    .ToList(),

                Connections = new()
            };
        });

        return result.ToList();
    }

    public static AccessPackageDto Convert(ConnectionQueryPackage package)
    {
        return new AccessPackageDto()
        {
            Id = package.Id,
            Urn = package.Urn,
            AreaId = package.AreaId,
        };
    }

    public static ResourceDto Convert(ConnectionQueryResource resource)
    {
        return new ResourceDto()
        {
            Id = resource.Id,
            Name = resource.Name,
            RefId = resource.RefId,
            Delegable = resource.Delegable,
            AccessListMode = resource.AccessListMode
        };
    }

    public static ConnectionInstanceDto Convert(ConnectionQueryInstance instance)
    {
        return new ConnectionInstanceDto()
        {
            ResourceRefId = instance.ResourceRefId,
            InstanceId = instance.InstanceId,
        };
    }

    public static List<AgentDto> ConvertToAgentDto(List<ConnectionQueryExtendedRecord> connections)
    {
        var agents = connections.GroupBy(c => c.ToId);
        var result = new List<AgentDto>();

        foreach (var agent in agents)
        {
            var entity = agent.First();
            var party = Convert(entity.To);
            var roles = agent.GroupBy(c => c.Role.Id);
            var roleAccess = new List<AgentDto.AgentRoleAccessPackages>();

            foreach (var role in roles)
            {
                var access = new AgentDto.AgentRoleAccessPackages
                {
                    Role = ConvertCompactRole(role.First().Role),
                    Packages = role.SelectMany(r => r.Packages.Select(p => ConvertCompactPackage(p))).Distinct().ToArray(),
                };

                roleAccess.Add(access);
            }

            result.Add(new AgentDto
            {
                Agent = party,
                Access = roleAccess,
            });
        }

        return result;
    }

    public static List<ClientDto> ConvertToClientDto(List<ConnectionQueryExtendedRecord> connections, bool useViaRole = false)
    {
        var clients = connections.GroupBy(c => c.FromId);
        var result = new List<ClientDto>();

        foreach (var client in clients)
        {
            var entity = client.First().From;
            var party = Convert(entity);
            var roles = client.GroupBy(c => c.Role.Id);
            var roleAccess = new List<ClientDto.RoleAccessPackages>();
            foreach (var role in roles)
            {
                var access = new ClientDto.RoleAccessPackages
                {
                    Role = ConvertCompactRole(useViaRole ? role.First().ViaRole : role.First().Role),
                    Packages = role.SelectMany(r => r.Packages.Select(p => ConvertCompactPackage(p))).Distinct().ToArray(),
                };

                roleAccess.Add(access);
            }

            result.Add(new ClientDto
            {
                Client = party,
                Access = roleAccess,
            });
        }

        return result;
    }
}
