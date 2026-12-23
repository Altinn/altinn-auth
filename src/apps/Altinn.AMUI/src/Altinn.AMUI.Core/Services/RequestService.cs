using Altinn.AMUI.Core.ClientInterfaces;
using Altinn.AMUI.Core.Configuration;
using Altinn.AMUI.Core.Constants;
using Altinn.AMUI.Core.Enums;
using Altinn.AMUI.Core.Exceptions;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.AccessPackage;
using Altinn.AMUI.Core.Models.AccessPackage.Frontend;
using Altinn.AMUI.Core.Models.Common;
using Altinn.AMUI.Core.Models.Common.Frontend;
using Altinn.AMUI.Core.Models.Request;
using Altinn.AMUI.Core.Models.Request.Frontend;
using Altinn.AMUI.Core.Models.ResourceRegistry.Frontend;
using Altinn.AMUI.Core.Services.Interfaces;
using Altinn.Authorization.ProblemDetails;
using Microsoft.FeatureManagement;

namespace Altinn.AMUI.Core.Services
{
    /// <inheritdoc />
    public class RequestService : IRequestService
    {
        private readonly IRequestClient _requestClient;
        private readonly IAccessPackageClient _accessPackageClient;
        private readonly ResourceHelper _resourceHelper;
        private readonly IFeatureManager _featureManager;

        /// <summary>
        /// Initializes a new instance of the <see cref="RequestService"/> class.
        /// </summary>
        /// <param name="requestClient">The request client.</param>
        /// <param name="accessPackageClient">The access package client.</param>
        /// <param name="resourceHelper">The resource helper.</param>
        /// <param name="featureManager">The feature manager.</param>
        public RequestService(IRequestClient requestClient, IAccessPackageClient accessPackageClient, ResourceHelper resourceHelper, IFeatureManager featureManager)
        {
            _requestClient = requestClient;
            _accessPackageClient = accessPackageClient;
            _resourceHelper = resourceHelper;
            _featureManager = featureManager;
        }

        /// <inheritdoc />
        public async Task<IEnumerable<RequestFE>> GetSentRequests(Guid party, Guid? to, List<RequestStatus> status, string type, CancellationToken cancellationToken)
        {
            PaginatedResult<Request> response = await _requestClient.GetSentRequests(party, to, status, type, cancellationToken);

            // filter old handled requests
            return (await RemoveOldHandledItems(response)).Select(MapToRequestFE);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<EnrichedResourceRequest>> GetEnrichedSentResourceRequests(Guid party, Guid? to, List<RequestStatus> status, string languageCode, CancellationToken cancellationToken)
        {
            PaginatedResult<Request> response = await _requestClient.GetSentRequests(party, to, status, "resource", cancellationToken);

            // filter old handled requests, so the modal matches the list
            return await MapToEnrichedResourceRequestList(await RemoveOldHandledItems(response), languageCode, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<RequestFE>> GetReceivedRequests(Guid party, Guid? from, List<RequestStatus> status, string type, CancellationToken cancellationToken)
        {
            PaginatedResult<Request> response = await _requestClient.GetReceivedRequests(party, from, status, type, cancellationToken);

            // filter old handled requests
            return (await RemoveOldHandledItems(response)).Select(MapToRequestFE);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<EnrichedResourceRequest>> GetEnrichedReceivedResourceRequests(Guid party, Guid? from, List<RequestStatus> status, string languageCode, CancellationToken cancellationToken)
        {
            PaginatedResult<Request> response = await _requestClient.GetReceivedRequests(party, from, status, "resource", cancellationToken);

            // filter old handled requests, so the modal matches the list
            return await MapToEnrichedResourceRequestList(await RemoveOldHandledItems(response), languageCode, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<EnrichedPackageRequest>> GetEnrichedSentPackageRequests(Guid party, Guid? to, List<RequestStatus> status, string languageCode, CancellationToken cancellationToken)
        {
            PaginatedResult<Request> response = await _requestClient.GetSentRequests(party, to, status, "package", cancellationToken);

            // filter old handled requests, so the modal matches the list
            return await MapToEnrichedPackageRequestList(await RemoveOldHandledItems(response), languageCode, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<EnrichedPackageRequest>> GetEnrichedReceivedPackageRequests(Guid party, Guid? from, List<RequestStatus> status, string languageCode, CancellationToken cancellationToken)
        {
            PaginatedResult<Request> response = await _requestClient.GetReceivedRequests(party, from, status, "package", cancellationToken);

            // filter old handled requests, so the modal matches the list
            return await MapToEnrichedPackageRequestList(await RemoveOldHandledItems(response), languageCode, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<RequestFE> GetRequest(Guid party, Guid id, CancellationToken cancellationToken)
        {
            Request response = await _requestClient.GetRequest(party, id, cancellationToken);
            return MapToRequestFE(response);
        }

        /// <inheritdoc />
        public async Task<RequestFE> GetDraftRequest(Guid id, string languageCode, CancellationToken cancellationToken)
        {
            Request response = await _requestClient.GetDraftRequest(id, cancellationToken);
            if (response.Type == "package")
            {
                return (await MapToEnrichedPackageRequestList(new[] { response }, languageCode, cancellationToken)).First();
            }

            return (await MapToEnrichedResourceRequestList(new[] { response }, languageCode, cancellationToken)).First();
        }

        /// <inheritdoc />
        public async Task<RequestFE> CreateResourceRequest(Guid party, Guid to, string resource, CancellationToken cancellationToken)
        {
            Request response = await _requestClient.CreateResourceRequest(party, to, resource, cancellationToken);
            return MapToRequestFE(response);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<RequestFE>> GetSentResourceRequestsV2(Guid party, Guid? to, List<RequestStatus> status, CancellationToken cancellationToken)
        {
            PaginatedResult<Request> response = await _requestClient.GetSentResourceRequestsV2(party, to, status, cancellationToken);
            return (await RemoveOldHandledItems(response)).Select(MapToRequestFE);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<EnrichedResourceRequest>> GetEnrichedReceivedResourceRequestsV2(Guid party, Guid? from, List<RequestStatus> status, string languageCode, CancellationToken cancellationToken)
        {
            PaginatedResult<Request> response = await _requestClient.GetReceivedResourceRequestsV2(party, from, status, cancellationToken);

            // filter old handled requests, so the modal matches the list
            return await MapToEnrichedResourceRequestList(await RemoveOldHandledItems(response), languageCode, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<Result<RequestFE>> CreateResourceRequestV2(Guid party, Guid to, string resource, IEnumerable<string> rightKeys, CancellationToken cancellationToken)
        {
            Result<Request> response = await _requestClient.CreateResourceRequestV2(party, to, resource, rightKeys, cancellationToken);
            if (response.IsProblem)
            {
                return response.Problem;
            }

            return MapToRequestFE(response.Value);
        }

        /// <inheritdoc />
        public async Task<Result<RequestFE>> UpdateResourceRequest(Guid party, Guid id, IEnumerable<string> rightKeys, CancellationToken cancellationToken)
        {
            Result<Request> response = await _requestClient.UpdateResourceRequest(party, id, rightKeys, cancellationToken);
            if (response.IsProblem)
            {
                return response.Problem;
            }

            return MapToRequestFE(response.Value);
        }

        /// <inheritdoc />
        public async Task<RequestFE> CreatePackageRequest(Guid party, Guid to, string package, CancellationToken cancellationToken)
        {
            Request response = await _requestClient.CreatePackageRequest(party, to, package, cancellationToken);
            return MapToRequestFE(response);
        }

        /// <inheritdoc />
        public async Task<RequestFE> WithdrawRequest(Guid party, Guid id, CancellationToken cancellationToken)
        {
            Request response = await _requestClient.WithdrawRequest(party, id, cancellationToken);
            return MapToRequestFE(response);
        }

        /// <inheritdoc />
        public async Task<RequestFE> ConfirmRequest(Guid party, Guid id, CancellationToken cancellationToken)
        {
            Request response = await _requestClient.ConfirmRequest(party, id, cancellationToken);
            return MapToRequestFE(response);
        }

        /// <inheritdoc />
        public async Task<RequestFE> RejectRequest(Guid party, Guid id, CancellationToken cancellationToken)
        {
            Request response = await _requestClient.RejectRequest(party, id, cancellationToken);
            return MapToRequestFE(response);
        }

        /// <inheritdoc />
        public async Task<RequestFE> ApproveRequest(Guid party, Guid id, CancellationToken cancellationToken)
        {
            Request response = await _requestClient.ApproveRequest(party, id, cancellationToken);
            return MapToRequestFE(response);
        }

        /// <inheritdoc />
        public async Task<Result<RequestFE>> ApproveRequestV2(Guid party, Guid id, IEnumerable<string> rightKeys, CancellationToken cancellationToken)
        {
            // The request API gives everything that was requested when the selection is empty,
            // so an empty selection is stopped here instead of being sent on
            if (rightKeys != null && !rightKeys.Any())
            {
                ValidationErrorBuilder errors = default;
                errors.Add(AmProblem.Required, "/rightKeys");
                errors.TryBuild(out ValidationProblemInstance emptySelection);
                return emptySelection;
            }

            Result<Request> response = await _requestClient.ApproveRequestV2(party, id, rightKeys, cancellationToken);
            if (response.IsProblem)
            {
                return response.Problem;
            }

            return MapToRequestFE(response.Value);
        }

        /// <inheritdoc />
        public async Task<int> GetSentRequestsCount(Guid party, Guid? to, List<RequestStatus> status, CancellationToken cancellationToken)
        {
            return await _requestClient.GetSentRequestsCount(party, to, status, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<int> GetReceivedRequestsCount(Guid party, Guid? from, List<RequestStatus> status, CancellationToken cancellationToken)
        {
            return await _requestClient.GetReceivedRequestsCount(party, from, status, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<IEnumerable<ReceivedRequestCountSubunitFE>> GetReceivedRequestsCountForSubunits(Guid party, Guid? from, List<RequestStatus> status, CancellationToken cancellationToken)
        {
            List<ReceivedRequestCountSubunit> response = await _requestClient.GetReceivedRequestsCountForSubunits(party, from, status, cancellationToken);
            return response.Select(x => new ReceivedRequestCountSubunitFE()
            {
                Party = PartyFE.FromEntity(x.Party),
                Count = x.Count
            });
        }

        private static RequestFE MapToRequestFE(Request x)
        {
            return new RequestFE()
            {
                Id = x.Id,
                From = PartyFE.FromEntity(x.From),
                To = PartyFE.FromEntity(x.To),
                Type = x.Type,
                Status = x.Status,
                ResourceId = x.Resource?.ReferenceId,
                RequestedRightKeys = x.Resource?.RequestedRightKeys,
                ApprovedRightKeys = x.Resource?.ApprovedRightKeys,
                PackageId = x.Package?.ReferenceId,
                LastUpdated = x.LastUpdated,
                LastUpdatedByName = x.LastUpdatedBy?.Name
            };
        }

        private async Task<IEnumerable<EnrichedResourceRequest>> MapToEnrichedResourceRequestList(IEnumerable<Request> list, string languageCode, CancellationToken cancellationToken)
        {
            Dictionary<string, ServiceResourceFE> resourceDictionary = [];
            var uniqueResourceIds = list
                .Select(x => x.Resource.ReferenceId)
                .Distinct();
            var resources = await _resourceHelper.EnrichResources(uniqueResourceIds, languageCode, cancellationToken);
            resourceDictionary = resources.ToDictionary(r => r.Identifier);

            return list.Select(x =>
            {
                RequestFE request = MapToRequestFE(x);

                if (!resourceDictionary.TryGetValue(request.ResourceId, out var resource))
                {
                    throw new ResourceNotFoundException($"Resource not found for ID: {request.ResourceId}");
                }

                return new EnrichedResourceRequest()
                {
                    Id = request.Id,
                    From = request.From,
                    To = request.To,
                    Type = request.Type,
                    Status = request.Status,
                    ResourceId = request.ResourceId,
                    RequestedRightKeys = request.RequestedRightKeys,
                    ApprovedRightKeys = request.ApprovedRightKeys,
                    LastUpdated = request.LastUpdated,
                    LastUpdatedByName = request.LastUpdatedByName ?? string.Empty,
                    Resource = resource
                };
            }).ToList();
        }

        private async Task<IEnumerable<EnrichedPackageRequest>> MapToEnrichedPackageRequestList(IEnumerable<Request> list, string languageCode, CancellationToken cancellationToken)
        {
            List<AccessPackage> packages = [];
            var uniquePackageIds = list
                .Select(x => x.Package.Id)
                .Distinct();

            foreach (var packageId in uniquePackageIds)
            {
                var package = await _accessPackageClient.GetAccessPackageById(languageCode, packageId, cancellationToken);
                if (package == null)
                {
                    throw new ResourceNotFoundException($"Access package not found for ID: {packageId}");
                }

                packages.Add(package);
            }

            Dictionary<Guid, AccessPackageFE> packageDictionary = (await _resourceHelper.MapToAccessPackagesFE(packages, cancellationToken))
                .ToDictionary(package => Guid.Parse(package.Id));

            return list.Select(x =>
            {
                RequestFE request = MapToRequestFE(x);
                var packageId = x.Package.Id;

                if (!packageDictionary.TryGetValue(packageId, out var package))
                {
                    throw new ResourceNotFoundException($"Access package not found for ID: {packageId}");
                }

                return new EnrichedPackageRequest()
                {
                    Id = request.Id,
                    From = request.From,
                    To = request.To,
                    Type = request.Type,
                    Status = request.Status,
                    PackageId = request.PackageId,
                    LastUpdated = request.LastUpdated,
                    LastUpdatedByName = request.LastUpdatedByName ?? string.Empty,
                    Package = package
                };
            }).ToList();
        }

        private async Task<IEnumerable<Request>> RemoveOldHandledItems(PaginatedResult<Request> requests)
        {
            // Older handled requests are found in the activity log when it is enabled
            DateTimeOffset oldestHandled = await _featureManager.IsEnabledAsync(FeatureFlags.EnableActivityLog)
                ? DateTimeOffset.UtcNow.AddDays(-28)
                : DateTimeOffset.UtcNow.AddYears(-1);

            return requests.Items.Where(item =>
            {
                bool isHandled = item.Status == RequestStatus.Approved
                    || item.Status == RequestStatus.ApprovedWithAdjustments
                    || item.Status == RequestStatus.Rejected;
                return !isHandled || item.LastUpdated > oldestHandled;
            });
        }
    }
}