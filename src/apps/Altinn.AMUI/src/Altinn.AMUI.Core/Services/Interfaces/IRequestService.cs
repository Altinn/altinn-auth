using Altinn.AMUI.Core.Enums;
using Altinn.AMUI.Core.Models.Request.Frontend;
using Altinn.Authorization.ProblemDetails;

namespace Altinn.AMUI.Core.Services.Interfaces
{
    /// <summary>
    /// Interface for service to handle requests
    /// </summary>
    public interface IRequestService
    {
        /// <summary>
        /// Get requests sent by a party
        /// </summary>
        /// <param name="party">The acting party asking for sent requests</param>
        /// <param name="to">The party the requests were sent to</param>
        /// <param name="status">The statuses to get</param>
        /// <param name="type">The type of requests to get. Either "resource" or "package"</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>List of sent requests</returns>
        Task<IEnumerable<RequestFE>> GetSentRequests(Guid party, Guid? to, List<RequestStatus> status, string type, CancellationToken cancellationToken);

        /// <summary>
        /// Get enriched resource requests sent by a party
        /// </summary>
        /// <param name="party">The acting party asking for sent requests</param>
        /// <param name="to">The party the requests were sent to</param>
        /// <param name="status">The statuses to get</param>
        /// <param name="languageCode">The language code for the response</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>List of enriched resource requests sent by a party</returns>
        Task<IEnumerable<EnrichedResourceRequest>> GetEnrichedSentResourceRequests(Guid party, Guid? to, List<RequestStatus> status, string languageCode, CancellationToken cancellationToken);

        /// <summary>
        /// Get enriched package requests sent by a party
        /// </summary>
        /// <param name="party">The acting party asking for sent requests</param>
        /// <param name="to">The party the requests were sent to</param>
        /// <param name="status">The statuses to get</param>
        /// <param name="languageCode">The language code for the response</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>List of enriched package requests sent by a party</returns>
        Task<IEnumerable<EnrichedPackageRequest>> GetEnrichedSentPackageRequests(Guid party, Guid? to, List<RequestStatus> status, string languageCode, CancellationToken cancellationToken);

        /// <summary>
        /// Get requests received by a party
        /// </summary>
        /// <param name="party">The acting party asking for received requests</param>
        /// <param name="from">The party who sent the requests</param>
        /// <param name="status">The statuses to get</param>
        /// <param name="type">The type of requests to get. Either "resource" or "package"</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>List of received requests</returns>
        Task<IEnumerable<RequestFE>> GetReceivedRequests(Guid party, Guid? from, List<RequestStatus> status, string type, CancellationToken cancellationToken);

        /// <summary>
        /// Get enriched resource requests received by a party
        /// </summary>
        /// <param name="party">The acting party asking for received requests</param>
        /// <param name="from">The party who sent the requests</param>
        /// <param name="status">The statuses to get</param>
        /// <param name="languageCode">The language code for the response</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>List of received requests</returns>
        Task<IEnumerable<EnrichedResourceRequest>> GetEnrichedReceivedResourceRequests(Guid party, Guid? from, List<RequestStatus> status, string languageCode, CancellationToken cancellationToken);

        /// <summary>
        /// Get enriched package requests received by a party
        /// </summary>
        /// <param name="party">The acting party asking for received requests</param>
        /// <param name="from">The party who sent the requests</param>
        /// <param name="status">The statuses to get</param>
        /// <param name="languageCode">The language code for the response</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>List of enriched package requests received by a party</returns>
        Task<IEnumerable<EnrichedPackageRequest>> GetEnrichedReceivedPackageRequests(Guid party, Guid? from, List<RequestStatus> status, string languageCode, CancellationToken cancellationToken);

        /// <summary>
        /// Get a single request by id
        /// </summary>
        /// <param name="party">The acting party asking for the request</param>
        /// <param name="id">The request id</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>The request</returns>
        Task<RequestFE> GetRequest(Guid party, Guid id, CancellationToken cancellationToken);

        /// <summary>
        /// Get a single draft request by id
        /// </summary>
        /// <param name="id">The request id</param>
        /// <param name="languageCode">The language code for the response</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>The request, enriched as either an <see cref="EnrichedResourceRequest"/> or an <see cref="EnrichedPackageRequest"/> depending on the request type</returns>
        Task<RequestFE> GetDraftRequest(Guid id, string languageCode, CancellationToken cancellationToken);

        /// <summary>
        /// Creates a new resource request
        /// </summary>
        /// <param name="party">The acting party creating the request</param>
        /// <param name="to">The party the request is directed to</param>
        /// <param name="resource">The resource to request</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>The request</returns>
        Task<RequestFE> CreateResourceRequest(Guid party, Guid to, string resource, CancellationToken cancellationToken);

        /// <summary>
        /// Get resource requests sent by a party, with the requested rights
        /// </summary>
        /// <param name="party">The acting party asking for sent requests</param>
        /// <param name="to">The party the requests were sent to</param>
        /// <param name="status">The statuses to get</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>List of sent requests</returns>
        Task<IEnumerable<RequestFE>> GetSentResourceRequestsV2(Guid party, Guid? to, List<RequestStatus> status, CancellationToken cancellationToken);

        /// <summary>
        /// Get enriched resource requests received by a party, with the requested and approved rights
        /// </summary>
        /// <param name="party">The acting party asking for received requests</param>
        /// <param name="from">The party who sent the requests</param>
        /// <param name="status">The statuses to get</param>
        /// <param name="languageCode">The language code for the response</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>List of received requests</returns>
        Task<IEnumerable<EnrichedResourceRequest>> GetEnrichedReceivedResourceRequestsV2(Guid party, Guid? from, List<RequestStatus> status, string languageCode, CancellationToken cancellationToken);

        /// <summary>
        /// Creates a new resource request for the given rights
        /// </summary>
        /// <param name="party">The acting party creating the request</param>
        /// <param name="to">The party the request is directed to</param>
        /// <param name="resource">The resource to request</param>
        /// <param name="rightKeys">The rights to request. Null or empty requests the whole resource</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>The request</returns>
        Task<Result<RequestFE>> CreateResourceRequestV2(Guid party, Guid to, string resource, IEnumerable<string> rightKeys, CancellationToken cancellationToken);

        /// <summary>
        /// Replaces the rights asked for in a pending resource request
        /// </summary>
        /// <param name="party">The acting party that sent the request</param>
        /// <param name="id">The request to change</param>
        /// <param name="rightKeys">The rights to request instead</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>The request</returns>
        Task<Result<RequestFE>> UpdateResourceRequest(Guid party, Guid id, IEnumerable<string> rightKeys, CancellationToken cancellationToken);

        /// <summary>
        /// Creates a new package request
        /// </summary>
        /// <param name="party">The acting party creating the request</param>
        /// <param name="to">The party the request is directed to</param>
        /// <param name="package">The package to request</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>The request</returns>
        Task<RequestFE> CreatePackageRequest(Guid party, Guid to, string package, CancellationToken cancellationToken);

        /// <summary>
        /// Withdraw a request by id
        /// </summary>
        /// <param name="party">The acting party withdrawing the request</param>
        /// <param name="id">The request id to withdraw</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>The request</returns>
        Task<RequestFE> WithdrawRequest(Guid party, Guid id, CancellationToken cancellationToken);

        /// <summary>
        /// Confirm a draft request (transitions Draft → Pending)
        /// </summary>
        /// <param name="party">The acting party confirming the request</param>
        /// <param name="id">The request id to confirm</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>The request</returns>
        Task<RequestFE> ConfirmRequest(Guid party, Guid id, CancellationToken cancellationToken);

        /// <summary>
        /// Reject a pending request
        /// </summary>
        /// <param name="party">The acting party rejecting the request</param>
        /// <param name="id">The request id to reject</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>The request</returns>
        Task<RequestFE> RejectRequest(Guid party, Guid id, CancellationToken cancellationToken);

        /// <summary>
        /// Approve a pending request
        /// </summary>
        /// <param name="party">The acting party approving the request</param>
        /// <param name="id">The request id to approve</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>The request</returns>
        Task<RequestFE> ApproveRequest(Guid party, Guid id, CancellationToken cancellationToken);

        /// <summary>
        /// Approve a pending request, giving the selected rights
        /// </summary>
        /// <param name="party">The acting party approving the request</param>
        /// <param name="id">The request id to approve</param>
        /// <param name="rightKeys">The rights to give. Null gives what was requested. An empty selection is not allowed</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>The request, or a validation problem</returns>
        Task<Result<RequestFE>> ApproveRequestV2(Guid party, Guid id, IEnumerable<string> rightKeys, CancellationToken cancellationToken);

        /// <summary>
        /// Get count of requests sent by a party
        /// </summary>
        /// <param name="party">The acting party asking for sent request count</param>
        /// <param name="to">The party the requests were sent to</param>
        /// <param name="status">The statuses to count</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Count of sent requests</returns>
        Task<int> GetSentRequestsCount(Guid party, Guid? to, List<RequestStatus> status, CancellationToken cancellationToken);

        /// <summary>
        /// Get count of requests received by a party
        /// </summary>
        /// <param name="party">The acting party asking for received request count</param>
        /// <param name="from">The party who sent the requests</param>
        /// <param name="status">The statuses to count</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Count of received requests</returns>
        Task<int> GetReceivedRequestsCount(Guid party, Guid? from, List<RequestStatus> status, CancellationToken cancellationToken);

        /// <summary>
        /// Get count of requests received by each subunit of a party
        /// </summary>
        /// <param name="party">The acting party (main unit) whose subunits are counted</param>
        /// <param name="from">The party who sent the requests</param>
        /// <param name="status">The statuses to count</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Count of received requests for each subunit</returns>
        Task<IEnumerable<ReceivedRequestCountSubunitFE>> GetReceivedRequestsCountForSubunits(Guid party, Guid? from, List<RequestStatus> status, CancellationToken cancellationToken);
    }
}
