using Altinn.Authorization.Api.Contracts.AccessManagement.ActivityLog;

namespace Altinn.AccessMgmt.Core.Services.Contracts;

/// <summary>
/// One page of filter values.
/// </summary>
public sealed record ActivityLogFilterValuePage(IReadOnlyList<ActivityLogFilterValueDto> Items, bool HasMore);
