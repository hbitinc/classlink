using System;
using ClassLink.Unity.Auth;
using UnityEngine;

// Test event adapter only; contains no production UI or input decisions.
public sealed class ValidationUI : MonoBehaviour, IAuthUI
{
    public event Action<AuthRequest> Submitted;
    public event Action CancelRequested;
    public void Submit(string payload = null) => Submitted?.Invoke(new AuthRequest(payload));
    public void Cancel() => CancelRequested?.Invoke();
    public void ShowState(AuthState state, AuthResponse response) { }
}
