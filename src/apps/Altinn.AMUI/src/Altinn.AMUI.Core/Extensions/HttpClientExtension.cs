namespace Altinn.AMUI.Core.Extensions
{
    /// <summary>
    /// This extension is created to make it easy to add a bearer token to a HttpRequests.
    /// </summary>
    public static class HttpClientExtension
    {
        /// <summary>
        /// Extension that add authorization header to request.
        /// </summary>
        /// <param name="httpClient">The HttpClient.</param>
        /// <param name="authorizationToken">the authorization token (jwt).</param>
        /// <param name="requestUri">The request Uri.</param>
        /// <param name="content">The http content.</param>
        /// <param name="platformAccessToken">The platformAccess tokens.</param>
        /// <returns>A HttpResponseMessage.</returns>
        public static Task<HttpResponseMessage> PostAsync(this HttpClient httpClient, string authorizationToken, string requestUri, HttpContent content, string platformAccessToken = null)
        {
            return httpClient.PostAsync(authorizationToken, requestUri, content, CancellationToken.None, platformAccessToken);
        }

        /// <summary>
        /// Extension that add authorization header to request.
        /// </summary>
        /// <param name="httpClient">The HttpClient.</param>
        /// <param name="authorizationToken">the authorization token (jwt).</param>
        /// <param name="requestUri">The request Uri.</param>
        /// <param name="content">The http content.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <param name="platformAccessToken">The platformAccess tokens.</param>
        /// <returns>A HttpResponseMessage.</returns>
        public static Task<HttpResponseMessage> PostAsync(this HttpClient httpClient, string authorizationToken, string requestUri, HttpContent content, CancellationToken cancellationToken, string platformAccessToken = null)
        {
            HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, requestUri);
            request.Headers.Add("Authorization", "Bearer " + authorizationToken);
            request.Content = content;
            if (!string.IsNullOrEmpty(platformAccessToken))
            {
                request.Headers.Add("PlatformAccessToken", platformAccessToken);
            }

            return httpClient.SendAsync(request, cancellationToken);
        }

        /// <summary>
        /// Extension that add authorization header to request.
        /// </summary>
        /// <param name="httpClient">The HttpClient.</param>
        /// <param name="authorizationToken">the authorization token (jwt).</param>
        /// <param name="requestUri">The request Uri.</param>
        /// <param name="content">The http content.</param>
        /// <param name="platformAccessToken">The platformAccess tokens.</param>
        /// <param name="cancellationToken">The cancellation tokens.</param>
        /// <returns>A HttpResponseMessage.</returns>
        public static Task<HttpResponseMessage> PutAsync(this HttpClient httpClient, string authorizationToken, string requestUri, HttpContent content, string platformAccessToken = null, CancellationToken cancellationToken = default)
        {
            HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Put, requestUri);
            request.Headers.Add("Authorization", "Bearer " + authorizationToken);
            request.Content = content;
            if (!string.IsNullOrEmpty(platformAccessToken))
            {
                request.Headers.Add("PlatformAccessToken", platformAccessToken);
            }

            return httpClient.SendAsync(request, cancellationToken);
        }

        /// <summary>
        /// Extension that add authorization header to request.
        /// </summary>
        /// <param name="httpClient">The HttpClient.</param>
        /// <param name="authorizationToken">the authorization token (jwt).</param>
        /// <param name="requestUri">The request Uri.</param>
        /// <param name="content">The http content.</param>
        /// <param name="platformAccessToken">The platformAccess tokens.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A HttpResponseMessage.</returns>
        public static Task<HttpResponseMessage> PatchAsync(this HttpClient httpClient, string authorizationToken, string requestUri, HttpContent content, string platformAccessToken = null, CancellationToken cancellationToken = default)
        {
            HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Patch, requestUri);
            request.Headers.Add("Authorization", "Bearer " + authorizationToken);
            request.Content = content;
            if (!string.IsNullOrEmpty(platformAccessToken))
            {
                request.Headers.Add("PlatformAccessToken", platformAccessToken);
            }

            return httpClient.SendAsync(request, cancellationToken);
        }

        /// <summary>
        /// Extension that adds authorization header and cancellation token to request.
        /// </summary>
        /// <param name="httpClient">The HttpClient.</param>
        /// <param name="authorizationToken">the authorization token (jwt).</param>
        /// <param name="requestUri">The request Uri.</param>
        /// <param name="platformAccessToken">The platformAccess tokens.</param>
        /// <param name="languageCode">The language code.</param>
        /// <returns>A HttpResponseMessage.</returns>
        public static Task<HttpResponseMessage> GetAsync(this HttpClient httpClient, string authorizationToken, string requestUri, string platformAccessToken = null, string languageCode = null)
        {
            return httpClient.GetAsync(authorizationToken, requestUri, CancellationToken.None, platformAccessToken, languageCode);
        }

        /// <summary>
        /// Extension that adds authorization header and cancellation token to request.
        /// </summary>
        /// <param name="httpClient">The HttpClient.</param>
        /// <param name="authorizationToken">the authorization token (jwt).</param>
        /// <param name="requestUri">The request Uri.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <param name="platformAccessToken">The platformAccess tokens.</param>
        /// <param name="languageCode">The language code.</param>
        /// <returns>A HttpResponseMessage.</returns>
        public static Task<HttpResponseMessage> GetAsync(this HttpClient httpClient, string authorizationToken, string requestUri, CancellationToken cancellationToken, string platformAccessToken = null, string languageCode = null)
        {
            HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.Add("Authorization", "Bearer " + authorizationToken);
            if (!string.IsNullOrEmpty(languageCode))
            {
                request.Headers.Add("Accept-Language", languageCode);
            }

            if (!string.IsNullOrEmpty(platformAccessToken))
            {
                request.Headers.Add("PlatformAccessToken", platformAccessToken);
            }

            return httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
        }

        /// <summary>
        /// Extension that add authorization header to request.
        /// </summary>
        /// <param name="httpClient">The HttpClient.</param>
        /// <param name="authorizationToken">the authorization token (jwt).</param>
        /// <param name="requestUri">The request Uri.</param>
        /// <param name="platformAccessToken">The platformAccess tokens.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A HttpResponseMessage.</returns>
        public static Task<HttpResponseMessage> DeleteAsync(this HttpClient httpClient, string authorizationToken, string requestUri, string platformAccessToken = null, CancellationToken cancellationToken = default)
        {
            return httpClient.DeleteAsync(authorizationToken, requestUri, cancellationToken, platformAccessToken);
        }

        /// <summary>
        /// Extension that add authorization header to request.
        /// </summary>
        /// <param name="httpClient">The HttpClient.</param>
        /// <param name="authorizationToken">the authorization token (jwt).</param>
        /// <param name="requestUri">The request Uri.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <param name="platformAccessToken">The platformAccess tokens.</param>
        /// <returns>A HttpResponseMessage.</returns>
        public static Task<HttpResponseMessage> DeleteAsync(this HttpClient httpClient, string authorizationToken, string requestUri, CancellationToken cancellationToken, string platformAccessToken = null)
        {
            HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Delete, requestUri);
            request.Headers.Add("Authorization", "Bearer " + authorizationToken);
            if (!string.IsNullOrEmpty(platformAccessToken))
            {
                request.Headers.Add("PlatformAccessToken", platformAccessToken);
            }

            return httpClient.SendAsync(request, cancellationToken);
        }

        /// <summary>
        /// Extension that add authorization header to request.
        /// </summary>
        /// <param name="httpClient">The HttpClient.</param>
        /// <param name="authorizationToken">the authorization token (jwt).</param>
        /// <param name="requestUri">The request Uri.</param>
        /// <param name="content">The http content.</param>
        /// <param name="platformAccessToken">The platformAccess tokens.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A HttpResponseMessage.</returns>
        public static Task<HttpResponseMessage> DeleteAsync(this HttpClient httpClient, string authorizationToken, string requestUri, HttpContent content, string platformAccessToken = null, CancellationToken cancellationToken = default)
        {
            HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Delete, requestUri);
            request.Headers.Add("Authorization", "Bearer " + authorizationToken);
            request.Content = content;
            if (!string.IsNullOrEmpty(platformAccessToken))
            {
                request.Headers.Add("PlatformAccessToken", platformAccessToken);
            }

            return httpClient.SendAsync(request, cancellationToken);
        }
    }
}
