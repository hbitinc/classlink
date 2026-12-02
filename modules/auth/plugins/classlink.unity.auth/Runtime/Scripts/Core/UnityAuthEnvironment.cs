using System;
using UnityEngine;

namespace ClassLink.Unity.Auth
{
    public sealed class UnityAuthEnvironment : IAuthEnvironment
    {
        public string DeviceId
        {
            get
            {
                var value = SystemInfo.deviceUniqueIdentifier;
                return value == SystemInfo.unsupportedIdentifier ? null : value;
            }
        }
        // A reachability hint, never proof of a working API. The adapter reports Unavailable separately.
        public bool NetworkAvailable => Application.internetReachability != NetworkReachability.NotReachable;
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        public void Quit() => Application.Quit();
    }
}
