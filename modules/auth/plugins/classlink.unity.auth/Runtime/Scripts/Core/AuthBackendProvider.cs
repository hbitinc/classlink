using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace ClassLink.Unity.Auth
{
    // The adapter supplies URLs, transport, wire field names and server date parsing.
    public abstract class AuthBackendProvider : ScriptableObject, IAuthBackend
    {
        public abstract Task<AuthStatusResponse> GetAuthStatusAsync(AuthRequest request, CancellationToken cancellationToken);
        public abstract Task<SetAuthResponse> SetAuthAsync(AuthRequest request, CancellationToken cancellationToken);
    }
}
