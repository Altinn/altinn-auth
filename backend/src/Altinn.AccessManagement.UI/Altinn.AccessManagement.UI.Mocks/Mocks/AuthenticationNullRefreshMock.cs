using System.Threading.Tasks;
using Altinn.AccessManagement.UI.Core.ClientInterfaces;
using Altinn.AccessManagement.UI.Mocks.Utils;

namespace Altinn.AccessManagement.UI.Mocks.Mocks
{
    /// <summary>
    /// Mock class for <see cref="IAuthenticationClient"></see> interface
    /// </summary>
    public class AuthenticationNullRefreshMock : IAuthenticationClient
    {
        /// <inheritdoc/>
        public Task<string> RefreshToken(CancellationToken cancellationToken = default)
        {
            return Task.FromResult<string>(null);
        }

        /// <inheritdoc/>
        public Task<string> GetPidEnrichedToken(CancellationToken cancellationToken = default)
        {
            return Task.FromResult<string>(null);
        }
    }
}
