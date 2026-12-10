using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ClassLink.Unity.Auth.UGUI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using XRInputSubsystem = UnityEngine.XR.XRInputSubsystem;

[assembly: InternalsVisibleTo("ClassLink.Unity.Auth.Validation.Tests")]
// This optional assembly is reached through a startup callback, never a reference from Auth.
[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]

namespace ClassLink.Unity.Auth.Oculus
{
    // Oculus XR Plugin supplies the native library. Do not load it on another XR provider.
    internal sealed class OculusHandInput : IAuthHandInput
    {
        // Fixed ovrp_GetHandState (v1.44) ABI, not GetHandState2/3. Leave space for
        // the wrist, 24 bone rotations, pinch strengths, confidences and timestamps.
        [StructLayout(LayoutKind.Explicit, Size = 512)]
        internal struct HandState
        {
            [FieldOffset(0)] public int status;
            [FieldOffset(416)] public int pinches;
            [FieldOffset(440)] public Quaternion orientation;
            [FieldOffset(456)] public Vector3 position;
            [FieldOffset(496)] private double requestedTime;
            [FieldOffset(504)] private double sampleTime;

            internal bool Valid
            {
                get
                {
                    const int tracked = 1, pointerValid = 2, systemGesture = 1 << 6, menu = 1 << 8;
                    var length = Quaternion.Dot(orientation, orientation);
                    return (status & (tracked | pointerValid | systemGesture | menu)) == (tracked | pointerValid)
                        && length > .9f && length < 1.1f && float.IsFinite(position.sqrMagnitude);
                }
            }
        }

        internal delegate int ReadHand(int step, int side, out HandState state);
        private readonly ReadHand read;
        private readonly Func<int> connected;
        private readonly XRInputSubsystem subsystem;
        private readonly TrackedDevice[] devices = new TrackedDevice[2];
        private readonly ButtonControl[] pinches = new ButtonControl[2];
        private const string Layout = "ClassLinkOculusHand";
        private int active;
        private bool unavailable;

        internal OculusHandInput(ReadHand read, Func<int> connected, XRInputSubsystem subsystem = null)
        {
            this.read = read;
            this.connected = connected;
            this.subsystem = subsystem;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        [DllImport("OVRPlugin", CallingConvention = CallingConvention.Cdecl)]
        private static extern int ovrp_GetHandState(int step, int side, out HandState state);

        [DllImport("OVRPlugin", CallingConvention = CallingConvention.Cdecl)]
        private static extern int ovrp_GetConnectedControllers();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            AuthXRPointerRig.CreateHandInput = () =>
            {
                var inputs = new List<XRInputSubsystem>();
                SubsystemManager.GetSubsystems(inputs);
                foreach (var input in inputs)
                    if (input.subsystemDescriptor.id == "oculus input")
                        return new OculusHandInput(ovrp_GetHandState, ovrp_GetConnectedControllers, input);
                return null;
            };
        }
#endif

        public void Poll()
        {
            if (unavailable) return;
            try
            {
                var running = subsystem == null || subsystem.running;
                active = running ? connected() : 0;
                for (var side = 0; side < 2; side++)
                {
                    const int renderStep = -1;
                    var state = default(HandState);
                    var tracked = running && read(renderStep, side, out state) == 0 && state.Valid;
                    if (tracked || devices[side] != null) Publish(side, tracked, state);
                }
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException ||
                                      e is BadImageFormatException)
            {
                Dispose();
                Debug.LogWarning("ClassLink: Oculus hand input unavailable. Controller input remains enabled. " + e.GetType().Name);
            }
        }

        public TrackedDevice PreferredHand(bool left)
        {
            // Some runtimes keep a tracked controller pose after the user puts it down.
            // Override that stale pose only when the hand, but not Touch, is connected.
            var side = left ? 0 : 1;
            var touch = 1 << side;
            var hand = 0x20 << side;
            return (active & (touch | hand)) == hand ? devices[side] : null;
        }

        private void Publish(int side, bool tracked, HandState state)
        {
            var device = devices[side];
            if (device == null || !device.added)
            {
                if (!tracked) return;
                if (InputSystem.LoadLayout(Layout) == null)
                    InputSystem.RegisterLayout(@"{""name"":""ClassLinkOculusHand"",""extend"":""TrackedDevice"",
                        ""controls"":[{""name"":""indexPressed"",""layout"":""Button""}]}");
                devices[side] = device = (TrackedDevice)InputSystem.AddDevice(Layout);
                InputSystem.SetDeviceUsage(device, side == 0 ? CommonUsages.LeftHand : CommonUsages.RightHand);
                pinches[side] = device.GetChildControl<ButtonControl>("indexPressed");
            }
            if (!tracked && !device.isTracked.isPressed) return;
            using (StateEvent.From(device, out var sample))
            {
                device.isTracked.WriteValueIntoEvent(tracked ? 1f : 0f, sample);
                device.trackingState.WriteValueIntoEvent(tracked ? 3 : 0, sample);
                if (tracked)
                {
                    // Convert the native right-handed aim pose to Unity tracking space.
                    var p = state.position;
                    var q = state.orientation;
                    device.devicePosition.WriteValueIntoEvent(new Vector3(p.x, p.y, -p.z), sample);
                    device.deviceRotation.WriteValueIntoEvent(new Quaternion(-q.x, -q.y, q.z, q.w), sample);
                }
                const int indexPinch = 1 << 1;
                pinches[side].WriteValueIntoEvent(tracked && (state.pinches & indexPinch) != 0 ? 1f : 0f, sample);
                // Apply before the rig chooses sources and before EventSystem processes clicks.
                InputState.Change(device, sample);
            }
        }

        public void Dispose()
        {
            unavailable = true;
            for (var i = 0; i < devices.Length; i++)
            {
                if (devices[i] != null && devices[i].added) InputSystem.RemoveDevice(devices[i]);
                devices[i] = null;
                pinches[i] = null;
            }
        }
    }
}
