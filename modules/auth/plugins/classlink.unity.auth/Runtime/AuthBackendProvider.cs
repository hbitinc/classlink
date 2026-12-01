using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace ClassLink.Unity.Auth
{
    // Derive in Assets; referenced providers are retained as serialized build dependencies.
    public abstract class AuthBackendProvider : ScriptableObject, IAuthBackend
    {
        public abstract Task<AuthResponse> AuthenticateAsync(AuthRequest request, CancellationToken cancellationToken);
    }
}
