using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Altinn.AMUI.Core.ClientInterfaces;
using Altinn.AMUI.Core.Enums;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.Common;
using Altinn.AMUI.Core.Models.Request;
using Altinn.AMUI.Mocks.Utils;
using Altinn.Authorization.ProblemDetails;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;


namespace Altinn.AMUI.Mocks.Mocks
{
    /// <summary>
    ///     Mock class for <see cref="IRequestClient"></see> interface
    /// </summary>
    public class RequestClientMock : IRequestClient
    {
        private static readonly JsonSerializerOptions options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };
        private readonly string dataFolder;

        // Party that triggers the handled-requests test data (mix of pending, recently handled and old handled requests)
        private static readonly Guid HandledRequestsTriggerParty = Guid.Parse("55555555-5555-5555-5555-555555555555");

        // The one handled request that should always be considered "recent" (within the last four weeks)
        private static readonly Guid RecentHandledRequestId = Guid.Parse("5a11ab1e-0000-0000-0000-000000000002");

        // The one handled request that should always be between four weeks and one year old
        private static readonly Guid HandledTwoMonthsAgoRequestId = Guid.Parse("5a11ab1e-0000-0000-0000-000000000005");

        // The request in receivedRequestsWithRightKeys.json that is already approved, so approving it again fails
        private static readonly Guid AlreadyHandledRequestId = Guid.Parse("c0ffee00-0000-0000-0000-000000000003");

        /// <summary>
        ///     Initializes a new instance of the <see cref="RequestClientMock" /> class
        /// </summary>
        public RequestClientMock(HttpClient httpClient,
            ILogger<RequestClientMock> logger,
            IHttpContextAccessor httpContextAccessor)
        {
            dataFolder = Path.Combine(Path.GetDirectoryName(new Uri(typeof(RequestClientMock).Assembly.Location).LocalPath), "Data");
        }

        /// <inheritdoc />
        public async Task<PaginatedResult<Request>> GetSentRequests(Guid party, Guid? to, List<RequestStatus> status, string type, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());

            string dataPath;
            if (type == "package")
            {
                dataPath = party == Guid.Parse("22222222-2222-2222-2222-222222222222")
                    ? Path.Combine(dataFolder, "Request", "sentPackageRequestsInvalidPackage.json")
                    : Path.Combine(dataFolder, "Request", "sentPackageRequests.json");
            }
            else
            {
                if (party == HandledRequestsTriggerParty)
                {
                    return await Task.FromResult(GetHandledRequestsMockData());
                }

                dataPath = party == Guid.Parse("22222222-2222-2222-2222-222222222222")
                    ? Path.Combine(dataFolder, "Request", "sentRequestsInvalidResource.json")
                    : party == Guid.Parse("33333333-3333-3333-3333-333333333333")
                        ? Path.Combine(dataFolder, "Request", "sentRequestsNullResource.json")
                        : Path.Combine(dataFolder, "Request", "sentRequests.json");
            }

            return await Task.FromResult(Util.GetMockData<PaginatedResult<Request>>(dataPath));
        }

        /// <inheritdoc />
        public async Task<PaginatedResult<Request>> GetReceivedRequests(Guid party, Guid? from, List<RequestStatus> status, string type, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());

            string dataPath;
            if (type == "package")
            {
                dataPath = party == Guid.Parse("22222222-2222-2222-2222-222222222222")
                    ? Path.Combine(dataFolder, "Request", "receivedPackageRequestsInvalidPackage.json")
                    : Path.Combine(dataFolder, "Request", "receivedPackageRequests.json");
            }
            else
            {
                if (party == HandledRequestsTriggerParty)
                {
                    return await Task.FromResult(GetHandledRequestsMockData());
                }

                dataPath = party == Guid.Parse("22222222-2222-2222-2222-222222222222")
                    ? Path.Combine(dataFolder, "Request", "receivedRequestsInvalidResource.json")
                    : Path.Combine(dataFolder, "Request", "receivedRequests.json");
            }

            return await Task.FromResult(Util.GetMockData<PaginatedResult<Request>>(dataPath));
        }

        /// <inheritdoc />
        public async Task<Request> GetRequest(Guid party, Guid id, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());

            string dataPath = Path.Combine(dataFolder, "Request", "singleRequest.json");
            return await Task.FromResult(Util.GetMockData<Request>(dataPath));
        }

        /// <inheritdoc />
        public async Task<Request> CreateResourceRequest(Guid party, Guid to, string resource, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());

            string dataPath = Path.Combine(dataFolder, "Request", "singleRequest.json");
            return await Task.FromResult(Util.GetMockData<Request>(dataPath));
        }

        /// <inheritdoc />
        public async Task<PaginatedResult<Request>> GetSentResourceRequestsV2(Guid party, Guid? to, List<RequestStatus> status, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());

            string dataPath = Path.Combine(dataFolder, "Request", "sentRequestsWithRightKeys.json");
            return await Task.FromResult(Util.GetMockData<PaginatedResult<Request>>(dataPath));
        }

        /// <inheritdoc />
        public async Task<PaginatedResult<Request>> GetReceivedResourceRequestsV2(Guid party, Guid? from, List<RequestStatus> status, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());

            string dataPath = Path.Combine(dataFolder, "Request", "receivedRequestsWithRightKeys.json");
            PaginatedResult<Request> result = Util.GetMockData<PaginatedResult<Request>>(dataPath);

            // Approved requests are stamped with the current time, so the one-year filter keeps them whenever the tests run
            foreach (Request request in result.Items.Where(r => r.Status == RequestStatus.Approved || r.Status == RequestStatus.ApprovedWithAdjustments))
            {
                request.LastUpdated = DateTimeOffset.UtcNow;
            }

            return await Task.FromResult(result);
        }

        /// <inheritdoc />
        public async Task<Result<Request>> CreateResourceRequestV2(Guid party, Guid to, string resource, IEnumerable<string> rightKeys, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());

            return await Task.FromResult(GetSingleRequestWithRightKeys(rightKeys));
        }

        /// <inheritdoc />
        public async Task<Result<Request>> UpdateResourceRequest(Guid party, Guid id, IEnumerable<string> rightKeys, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());

            return await Task.FromResult(GetSingleRequestWithRightKeys(rightKeys));
        }

        /// <inheritdoc />
        public async Task<Request> CreatePackageRequest(Guid party, Guid to, string package, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());

            string dataPath = party == Guid.Parse("33333333-3333-3333-3333-333333333333")
                ? Path.Combine(dataFolder, "Request", "singlePackageRequestNullPackage.json")
                : Path.Combine(dataFolder, "Request", "singlePackageRequest.json");
            return await Task.FromResult(Util.GetMockData<Request>(dataPath));
        }

        /// <inheritdoc />
        public async Task<Request> WithdrawRequest(Guid party, Guid id, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerRequest(id);

            string dataPath = Path.Combine(dataFolder, "Request", "singleRequest.json");
            return await Task.FromResult(Util.GetMockData<Request>(dataPath));
        }

        /// <inheritdoc />
        public async Task<Request> ConfirmRequest(Guid party, Guid id, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerRequest(id);

            string dataPath = Path.Combine(dataFolder, "Request", "singleRequest.json");
            return await Task.FromResult(Util.GetMockData<Request>(dataPath));
        }

        /// <inheritdoc />
        public async Task<Request> RejectRequest(Guid party, Guid id, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());

            string dataPath = Path.Combine(dataFolder, "Request", "singleRequest.json");
            return await Task.FromResult(Util.GetMockData<Request>(dataPath));
        }

        /// <inheritdoc />
        public async Task<Request> ApproveRequest(Guid party, Guid id, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());

            string dataPath = Path.Combine(dataFolder, "Request", "singleRequest.json");
            return await Task.FromResult(Util.GetMockData<Request>(dataPath));
        }

        /// <inheritdoc />
        public async Task<Result<Request>> ApproveRequestV2(Guid party, Guid id, IEnumerable<string> rightKeys, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());

            if (id == AlreadyHandledRequestId)
            {
                return await Task.FromResult<Result<Request>>(GetValidationProblem("AM.VLD-00036"));
            }

            if (rightKeys?.Contains("unknown") == true)
            {
                return await Task.FromResult<Result<Request>>(GetValidationProblem("AM.VLD-00054"));
            }

            if (rightKeys?.Contains("not-delegable-by-user") == true)
            {
                return await Task.FromResult<Result<Request>>(GetValidationProblem("AM.VLD-00056"));
            }

            // The request API decides the status. Here a selection always counts as an adjustment
            bool hasSelection = rightKeys?.Any() == true;
            Request request = Util.GetMockData<Request>(Path.Combine(dataFolder, "Request", "singleRequest.json"));
            request.Status = hasSelection ? RequestStatus.ApprovedWithAdjustments : RequestStatus.Approved;
            request.Resource.ApprovedRightKeys = hasSelection ? rightKeys : null;
            return await Task.FromResult<Result<Request>>(request);
        }

        public async Task<Request> GetDraftRequest(Guid id, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(id.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(id.ToString());

            string dataPath = Path.Combine(dataFolder, "Request", "draftRequest.json");
            if (id == Guid.Parse("22222222-2222-2222-2222-222222222222"))
            {
                dataPath = Path.Combine(dataFolder, "Request", "draftRequestInvalidResource.json");
            }
            else if (id == Guid.Parse("44444444-4444-4444-4444-444444444444"))
            {
                dataPath = Path.Combine(dataFolder, "Request", "draftPackageRequest.json");
            }
            else if (id == Guid.Parse("44444444-4444-4444-4444-444444444442"))
            {
                dataPath = Path.Combine(dataFolder, "Request", "draftPackageRequestByggesoknad.json");
            }
            else if (id == Guid.Parse("44444444-4444-4444-4444-444444444440"))
            {
                dataPath = Path.Combine(dataFolder, "Request", "draftPackageRequestConfirmError.json");
            }

            return await Task.FromResult(Util.GetMockData<Request>(dataPath));
        }

        /// <inheritdoc />
        public async Task<int> GetSentRequestsCount(Guid party, Guid? to, List<RequestStatus> status, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());

            return await Task.FromResult(3);
        }

        /// <inheritdoc />
        public async Task<int> GetReceivedRequestsCount(Guid party, Guid? from, List<RequestStatus> status, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());

            return await Task.FromResult(3);
        }

        /// <inheritdoc />
        public async Task<List<ReceivedRequestCountSubunit>> GetReceivedRequestsCountForSubunits(Guid party, Guid? from, List<RequestStatus> status, CancellationToken cancellationToken)
        {
            ThrowExceptionIfTriggerParty(party.ToString());
            ThrowHttpStatusExceptionIfTriggerParty(party.ToString());

            string dataPath = Path.Combine(dataFolder, "Request", "receivedRequestsCountSubunits.json");
            return await Task.FromResult(Util.GetMockData<List<ReceivedRequestCountSubunit>>(dataPath));
        }

        // Loads the handled-requests test data and stamps the handled requests from the last year relative to
        // the current time, so the age filter tests stay deterministic regardless of when they run.
        private PaginatedResult<Request> GetHandledRequestsMockData()
        {
            string dataPath = Path.Combine(dataFolder, "Request", "handledRequestsFilter.json");
            PaginatedResult<Request> result = Util.GetMockData<PaginatedResult<Request>>(dataPath);

            foreach (Request request in result.Items.Where(r => r.Id == RecentHandledRequestId))
            {
                request.LastUpdated = DateTimeOffset.UtcNow;
            }

            foreach (Request request in result.Items.Where(r => r.Id == HandledTwoMonthsAgoRequestId))
            {
                request.LastUpdated = DateTimeOffset.UtcNow.AddMonths(-2);
            }

            return result;
        }

        private Result<Request> GetSingleRequestWithRightKeys(IEnumerable<string> rightKeys)
        {
            if (rightKeys?.Contains("unknown") == true)
            {
                return GetValidationProblem("AM.VLD-00054");
            }

            Request request = Util.GetMockData<Request>(Path.Combine(dataFolder, "Request", "singleRequest.json"));
            request.Resource.RequestedRightKeys = rightKeys;
            return request;
        }

        // The problem the client makes from a 400 response from the request API with the given validation error code
        private static ValidationProblemInstance GetValidationProblem(string errorCode)
        {
            return ProblemMapper.MapToAmUiValidationProblem($@"{{ ""status"": 400, ""validationErrors"": [{{ ""code"": ""{errorCode}"" }}] }}");
        }

        private static void ThrowExceptionIfTriggerParty(string id)
        {
            if (id == "00000000-0000-0000-0000-000000000000")
            {
                throw new Exception("Simulated internal error");
            }
        }

        private static void ThrowHttpStatusExceptionIfTriggerParty(string id)
        {
            if (id == "11111111-1111-1111-1111-111111111111")
            {
                throw new HttpStatusException("StatusError", "Simulated backend error", HttpStatusCode.BadRequest, "");
            }
        }

        private static void ThrowHttpStatusExceptionIfTriggerRequest(Guid id)
        {
            if (id == Guid.Parse("44444444-4444-4444-4444-444444444440"))
            {
                throw new HttpStatusException("StatusError", "Simulated confirm/withdraw error", HttpStatusCode.BadRequest, "");
            }
        }
    }
}