using System;
using System.Runtime.CompilerServices;
using UnityEngine.InputSystem;

[assembly: InternalsVisibleTo("ClassLink.Unity.Auth.Oculus")]
[assembly: InternalsVisibleTo("ClassLink.Unity.Auth.Validation.Tests")]

namespace ClassLink.Unity.Auth.UGUI
{
    // An optional provider owns only its scene's additional input devices.
    internal interface IAuthHandInput : IDisposable
    {
        void Poll();
        TrackedDevice PreferredHand(bool left);
    }
}
