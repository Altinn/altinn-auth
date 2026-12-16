using System.Net;
using System.Text;
using System.Text.Json;
using Altinn.AMUI.Core.ClientInterfaces;
using Altinn.AMUI.Core.Enums;
using Altinn.AMUI.Core.Extensions;
using Altinn.AMUI.Core.Helpers;
using Altinn.AMUI.Core.Models.Common;
using Altinn.AMUI.Core.Models.Request;
using Altinn.AMUI.Integration.Configuration;
using Altinn.AMUI.Integration.Util;
using Altinn.Authorization.ProblemDetails;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Altinn.AMUI.Integration.Clients
{
    /// <summary>
    /// Client for interacting with the Request API
    /// </summary>
    public class RequestClient : IRequestClient
    {
        private readonly ILogger _logger;
        private readonly HttpClient _client;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly PlatformSettings _platformSettings;

        /// <summary>
        /// Initializes a new instance of the <see cref="RequestClient"/> class
        /// </summary>
        /// <param name="httpClient">the handler for httpclient service</param>
        /// <param name="logger">the handler for logger service</param>
        /// <param name="httpContextAccessor">the handler for httpcontextaccessor service</param>
        /// <param name="platformSettings"> platform settings configuration</param>
        public RequestClient(
            HttpClient httpClient,
            ILogger<RequestClient> logger,
            IHttpContextAccessor httpContextAccessor,
            IOptions<PlatformSettings> platformSettings)
        {
            _logger = logger;
            _platformSettings = platformSettings.Value;
            httpClient.BaseAddress = new Uri(_platformSettings.ApiAccessManagementEndpoint + "v1/");
            httpClient.DefaultRequestHeaders.Add(_platformSettings.SubscriptionKeyHeaderName, _platformSettings.SubscriptionKey);
            _client = httpClient;
            _httpContextAccessor = httpContextAccessor;
        }

        /// <inheritdoc />
        public async Task<PaginatedResult<Request>> GetSentRequests(Guid party, Guid? to, List<RequestStatus> status, string type, CancellationToken cancellationToken)
        {
            try
            {
                var queryParams = new Dictionary<string, string>
                {
                    { "party", party.ToString() }
                };

                if (to.HasValue)
                {
                    queryParams.Add("to", to.Value.ToString());
                }

                var statusParams = status?.Select(s => new KeyValuePair<string, string>("status", s.ToString())) ?? [];

                if (!string.IsNullOrEmpty(type))
                {
                    queryParams.Add("type", type);
                }

                string endpointUrl = QueryHelpers.AddQueryString("enduser/request/sent", queryParams.Concat(statusParams));
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var httpResponse = await _client.GetAsync(token, endpointUrl, cancellationToken);
                return await ClientUtils.DeserializeIfSuccessfullStatusCode<PaginatedResult<Request>>(httpResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // GetSentRequests // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<PaginatedResult<Request>> GetReceivedRequests(Guid party, Guid? from, List<RequestStatus> status, string type, CancellationToken cancellationToken)
        {
            try
            {
                var queryParams = new Dictionary<string, string>
                {
                    { "party", party.ToString() }
                };

                if (from.HasValue)
                {
                    queryParams.Add("from", from.Value.ToString());
                }

                var statusParams = status?.Select(s => new KeyValuePair<string, string>("status", s.ToString())) ?? [];

                if (!string.IsNullOrEmpty(type))
                {
                    queryParams.Add("type", type);
                }

                string endpointUrl = QueryHelpers.AddQueryString("enduser/request/received", queryParams.Concat(statusParams));
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var httpResponse = await _client.GetAsync(token, endpointUrl, cancellationToken);
                return await ClientUtils.DeserializeIfSuccessfullStatusCode<PaginatedResult<Request>>(httpResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // GetReceivedRequests // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<Request> GetRequest(Guid party, Guid id, CancellationToken cancellationToken)
        {
            try
            {
                string endpointUrl = QueryHelpers.AddQueryString($"enduser/request/{id}", "party", party.ToString());
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var httpResponse = await _client.GetAsync(token, endpointUrl, cancellationToken);
                return await ClientUtils.DeserializeIfSuccessfullStatusCode<Request>(httpResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // GetRequest // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<Request> GetDraftRequest(Guid id, CancellationToken cancellationToken)
        {
            try
            {
                string endpointUrl = $"enduser/request/draft?id={id}";
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var httpResponse = await _client.GetAsync(token, endpointUrl, cancellationToken);
                return await ClientUtils.DeserializeIfSuccessfullStatusCode<Request>(httpResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // GetDraftRequest // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<Request> CreateResourceRequest(Guid party, Guid to, string resource, CancellationToken cancellationToken)
        {
            try
            {
                string endpointUrl = $"enduser/request/resource?party={party}&to={to}&resource={resource}";
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var httpResponse = await _client.PostAsync(token, endpointUrl, null, cancellationToken);
                return await ClientUtils.DeserializeIfSuccessfullStatusCode<Request>(httpResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // CreateResourceRequest // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<PaginatedResult<Request>> GetSentResourceRequestsV2(Guid party, Guid? to, List<RequestStatus> status, CancellationToken cancellationToken)
        {
            try
            {
                var queryParams = new Dictionary<string, string>
                {
                    { "party", party.ToString() },
                    { "type", "resource" }
                };

                if (to.HasValue)
                {
                    queryParams.Add("to", to.Value.ToString());
                }

                var statusParams = status?.Select(s => new KeyValuePair<string, string>("status", s.ToString())) ?? [];

                string endpointUrl = QueryHelpers.AddQueryString($"{_platformSettings.ApiAccessManagementEndpoint}v2/enduser/request/sent", queryParams.Concat(statusParams));
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var httpResponse = await _client.GetAsync(token, endpointUrl, cancellationToken);
                return await ClientUtils.DeserializeIfSuccessfullStatusCode<PaginatedResult<Request>>(httpResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // GetSentResourceRequestsV2 // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<PaginatedResult<Request>> GetReceivedResourceRequestsV2(Guid party, Guid? from, List<RequestStatus> status, CancellationToken cancellationToken)
        {
            try
            {
                var queryParams = new Dictionary<string, string>
                {
                    { "party", party.ToString() },
                    { "type", "resource" }
                };

                if (from.HasValue)
                {
                    queryParams.Add("from", from.Value.ToString());
                }

                var statusParams = status?.Select(s => new KeyValuePair<string, string>("status", s.ToString())) ?? [];

                string endpointUrl = QueryHelpers.AddQueryString($"{_platformSettings.ApiAccessManagementEndpoint}v2/enduser/request/received", queryParams.Concat(statusParams));
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var httpResponse = await _client.GetAsync(token, endpointUrl, cancellationToken);
                return await ClientUtils.DeserializeIfSuccessfullStatusCode<PaginatedResult<Request>>(httpResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // GetReceivedResourceRequestsV2 // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<Result<Request>> CreateResourceRequestV2(Guid party, Guid to, string resource, IEnumerable<string> rightKeys, CancellationToken cancellationToken)
        {
            try
            {
                string endpointUrl = $"{_platformSettings.ApiAccessManagementEndpoint}v2/enduser/request/resource?party={party}&to={to}&resource={Uri.EscapeDataString(resource)}";
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
                StringContent requestBody = rightKeys?.Any() == true
                    ? new StringContent(JsonSerializer.Serialize(new { requestedRightKeys = rightKeys }), Encoding.UTF8, "application/json")
                    : null;

                var httpResponse = await _client.PostAsync(token, endpointUrl, requestBody, cancellationToken);
                return await DeserializeRequestOrValidationProblem(httpResponse, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // CreateResourceRequestV2 // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<Result<Request>> UpdateResourceRequest(Guid party, Guid id, IEnumerable<string> rightKeys, CancellationToken cancellationToken)
        {
            try
            {
                string endpointUrl = $"{_platformSettings.ApiAccessManagementEndpoint}v2/enduser/request/sent/resource?party={party}&id={id}";
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
                StringContent requestBody = new StringContent(JsonSerializer.Serialize(new { requestedRightKeys = rightKeys }), Encoding.UTF8, "application/json");

                var httpResponse = await _client.PutAsync(token, endpointUrl, requestBody, null, cancellationToken);
                return await DeserializeRequestOrValidationProblem(httpResponse, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // UpdateResourceRequest // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<Request> CreatePackageRequest(Guid party, Guid to, string package, CancellationToken cancellationToken)
        {
            try
            {
                string endpointUrl = $"enduser/request/package?party={party}&to={to}&package={package}";
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var httpResponse = await _client.PostAsync(token, endpointUrl, null, cancellationToken);
                return await ClientUtils.DeserializeIfSuccessfullStatusCode<Request>(httpResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // CreatePackageRequest // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<Request> WithdrawRequest(Guid party, Guid id, CancellationToken cancellationToken)
        {
            try
            {
                string endpointUrl = $"enduser/request/sent/withdraw?party={party}&id={id}";
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var httpResponse = await _client.PutAsync(token, endpointUrl, null, null, cancellationToken);
                return await ClientUtils.DeserializeIfSuccessfullStatusCode<Request>(httpResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // WithdrawRequest // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<Request> ConfirmRequest(Guid party, Guid id, CancellationToken cancellationToken)
        {
            try
            {
                string endpointUrl = $"enduser/request/draft/confirm?party={party}&id={id}";
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var httpResponse = await _client.PutAsync(token, endpointUrl, null, null, cancellationToken);
                return await ClientUtils.DeserializeIfSuccessfullStatusCode<Request>(httpResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // ConfirmRequest // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<Request> RejectRequest(Guid party, Guid id, CancellationToken cancellationToken)
        {
            try
            {
                string endpointUrl = $"enduser/request/received/reject?party={party}&id={id}";
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var httpResponse = await _client.PutAsync(token, endpointUrl, null, null, cancellationToken);
                return await ClientUtils.DeserializeIfSuccessfullStatusCode<Request>(httpResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // RejectRequest // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<Request> ApproveRequest(Guid party, Guid id, CancellationToken cancellationToken)
        {
            try
            {
                string endpointUrl = $"enduser/request/received/approve?party={party}&id={id}";
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var httpResponse = await _client.PutAsync(token, endpointUrl, null, null, cancellationToken);
                return await ClientUtils.DeserializeIfSuccessfullStatusCode<Request>(httpResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // ApproveRequest // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<Result<Request>> ApproveRequestV2(Guid party, Guid id, IEnumerable<string> rightKeys, CancellationToken cancellationToken)
        {
            try
            {
                string endpointUrl = $"{_platformSettings.ApiAccessManagementEndpoint}v2/enduser/request/received/approve?party={party}&id={id}";
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);
                StringContent requestBody = rightKeys?.Any() == true
                    ? new StringContent(JsonSerializer.Serialize(new { rightKeys }), Encoding.UTF8, "application/json")
                    : null;

                var httpResponse = await _client.PutAsync(token, endpointUrl, requestBody, null, cancellationToken);
                return await DeserializeRequestOrValidationProblem(httpResponse, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // ApproveRequestV2 // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<int> GetSentRequestsCount(Guid party, Guid? to, List<RequestStatus> status, CancellationToken cancellationToken)
        {
            try
            {
                var queryParams = new Dictionary<string, string>
                {
                    { "party", party.ToString() }
                };

                if (to.HasValue)
                {
                    queryParams.Add("to", to.Value.ToString());
                }

                var statusParams = status?.Select(s => new KeyValuePair<string, string>("status", s.ToString())) ?? [];

                string endpointUrl = QueryHelpers.AddQueryString("enduser/request/sent/count", queryParams.Concat(statusParams));
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var httpResponse = await _client.GetAsync(token, endpointUrl, cancellationToken);
                return await ClientUtils.DeserializeIfSuccessfullStatusCode<int>(httpResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // GetSentRequestsCount // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<int> GetReceivedRequestsCount(Guid party, Guid? from, List<RequestStatus> status, CancellationToken cancellationToken)
        {
            try
            {
                var queryParams = new Dictionary<string, string>
                {
                    { "party", party.ToString() }
                };

                if (from.HasValue)
                {
                    queryParams.Add("from", from.Value.ToString());
                }

                var statusParams = status?.Select(s => new KeyValuePair<string, string>("status", s.ToString())) ?? [];

                string endpointUrl = QueryHelpers.AddQueryString("enduser/request/received/count", queryParams.Concat(statusParams));
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var httpResponse = await _client.GetAsync(token, endpointUrl, cancellationToken);
                return await ClientUtils.DeserializeIfSuccessfullStatusCode<int>(httpResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // GetReceivedRequestsCount // Exception");
                throw;
            }
        }

        /// <inheritdoc />
        public async Task<List<ReceivedRequestCountSubunit>> GetReceivedRequestsCountForSubunits(Guid party, Guid? from, List<RequestStatus> status, CancellationToken cancellationToken)
        {
            try
            {
                var queryParams = new Dictionary<string, string>
                {
                    { "party", party.ToString() }
                };

                if (from.HasValue)
                {
                    queryParams.Add("from", from.Value.ToString());
                }

                var statusParams = status?.Select(s => new KeyValuePair<string, string>("status", s.ToString())) ?? [];

                string endpointUrl = QueryHelpers.AddQueryString("enduser/request/received/count/subunits", queryParams.Concat(statusParams));
                string token = JwtTokenUtil.GetTokenFromContext(_httpContextAccessor.HttpContext, _platformSettings.JwtCookieName);

                var httpResponse = await _client.GetAsync(token, endpointUrl, cancellationToken);
                return await ClientUtils.DeserializeIfSuccessfullStatusCode<List<ReceivedRequestCountSubunit>>(httpResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AccessManagement.UI // RequestClient // GetReceivedRequestsCountForSubunits // Exception");
                throw;
            }
        }

        private static async Task<Result<Request>> DeserializeRequestOrValidationProblem(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            if (response.StatusCode == HttpStatusCode.BadRequest
                && ProblemMapper.MapToAmUiValidationProblem(await response.Content.ReadAsStringAsync(cancellationToken)) is { } validationProblem)
            {
                return validationProblem;
            }

            return await ClientUtils.DeserializeIfSuccessfullStatusCode<Request>(response);
        }
    }
}
