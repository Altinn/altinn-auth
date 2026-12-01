namespace Altinn.AccessManagement.UI.Core.ClientInterfaces
{
    /// <summary>
    /// Authentication interface.
    /// </summary>
    public interface IAuthenticationClient
    {
        /// <summary>
        /// Refreshes the AltinnStudioRuntime JwtToken.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Response message from Altinn Platform with refreshed token.</returns>
        Task<string> RefreshToken(CancellationToken cancellationToken = default);

        /// <summary>
        /// Refreshes the AltinnStudioRuntime JwtToken and enriches it with PID when available.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Response message from Altinn Platform with refreshed token.</returns>
        Task<string> GetPidEnrichedToken(CancellationToken cancellationToken = default);
    }
}
