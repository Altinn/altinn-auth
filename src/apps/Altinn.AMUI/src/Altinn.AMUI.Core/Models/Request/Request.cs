namespace Altinn.AMUI.Core.Models.Request;

/// <summary>
/// Response dto for a resource request
/// </summary>
public class Request : RequestDto
{
    /// <summary>
    /// Resource that is requested
    /// </summary>
    public RequestResourceReferenceDto Resource { get; set; }

    /// <summary>
    /// Requested package
    /// </summary>
    public RequestReferenceDto Package { get; set; }
}

/// <summary>
/// Resource reference
/// </summary>
public class RequestReferenceDto
{
    /// <summary>
    /// Unique identifier
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identifying the resource
    /// </summary>
    public string ReferenceId { get; set; }
}

/// <summary>
/// Resource reference with the requested rights
/// </summary>
public class RequestResourceReferenceDto : RequestReferenceDto
{
    /// <summary>
    /// The rights (right keys) that are requested. Empty when the whole resource is requested
    /// </summary>
    public IEnumerable<string> RequestedRightKeys { get; set; }

    /// <summary>
    /// The rights (right keys) that were given when the request was approved. Null until the request is approved
    /// </summary>
    public IEnumerable<string> ApprovedRightKeys { get; set; }
}
