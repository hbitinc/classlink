using System;
using ClassLink.Unity.Auth;
using UnityEngine;

public sealed class ValidationUI : MonoBehaviour, IAuthUI
{
    public event Action<string> Submitted;
    public event Action PrimaryRequested;
    public event Action ExitRequested;
    public void Submit(string code = "123456") => Submitted?.Invoke(code);
    public void Primary() => PrimaryRequested?.Invoke();
    public void Exit() => ExitRequested?.Invoke();
    public void Present(AuthPresentation presentation) { }
}
