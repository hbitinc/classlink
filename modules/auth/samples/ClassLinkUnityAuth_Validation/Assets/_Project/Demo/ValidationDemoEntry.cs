#if UNITY_EDITOR || (CLASSLINK_AUTH_VALIDATION_DEMO && DEVELOPMENT_BUILD)
using ClassLink.Unity.Auth.UGUI;
using UnityEngine;

namespace ClassLink.Unity.Auth.Validation.Demo
{
    public sealed class ValidationDemoEntry : MonoBehaviour
    {
        private System.Collections.IEnumerator Start()
        {
            var ui = FindFirstObjectByType<AuthUGUIView>();
            if (ui == null) yield break;
            // Initial encrypted-cache/status checks may keep the panels hidden for a few frames.
            while (ui != null && ui.Screen == AuthScreen.Hidden) yield return null;
            if (ui == null || ui.Screen != AuthScreen.Entry) yield break;
            // Keep the actual six-digit UI. Any six digits are accepted by the demo backend.
            ui.ClearCode();
            for (var i = 0; i < AuthUGUIView.CodeLength; i++) ui.PressDigit(0);
        }
    }
}
#endif
