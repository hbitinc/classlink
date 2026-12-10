using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;

namespace ClassLink.Unity.Auth.UGUI
{
    // Resolve capabilities once per device. No loader, interaction toolkit or vendor types.
    internal sealed class AuthXRPointerSource
    {
        public readonly TrackedDevice device;
        public readonly Vector3Control position;
        public readonly QuaternionControl rotation;
        public readonly AxisControl select;
        public readonly bool isHand;
        private readonly ButtonControl aimTracked;
        private readonly ButtonControl ready;

        public AuthXRPointerSource(TrackedDevice device)
        {
            this.device = device;
            position = device.TryGetChildControl<Vector3Control>("pointerPosition");
            rotation = device.TryGetChildControl<QuaternionControl>("pointerRotation");
            select = device.TryGetChildControl<AxisControl>("pinchValue");
            if (select != null)
                ready = device.TryGetChildControl<ButtonControl>("pinchReady");
            else
            {
                select = device.TryGetChildControl<AxisControl>("pointerActivateValue");
                ready = device.TryGetChildControl<ButtonControl>("pointerActivateReady");
            }

            if (select != null)
            {
                // A hand's grip pose is not its pointing pose.
                isHand = true;
                aimTracked = device.TryGetChildControl<ButtonControl>("pointer/isTracked");
                return;
            }

            // Some tracked hand devices expose an aim pose directly and a binary index pinch.
            select = device.TryGetChildControl<ButtonControl>("indexPressed");
            if (select != null) isHand = true;
            else if (device is XRController)
                select = device.TryGetChildControl<AxisControl>("trigger") ??
                    device.TryGetChildControl<ButtonControl>("triggerPressed");
            position ??= device.devicePosition;
            rotation ??= device.deviceRotation;
        }

        public bool Supported => position != null && rotation != null && select != null;
        public bool Tracked => device.added && device.enabled && device.isTracked.isPressed &&
            (aimTracked == null || aimTracked.isPressed);
        public bool Ready => ready == null || ready.isPressed;
        public bool Released => select.ReadValue() <= (isHand ? .25f : .1f);
        // PressAndRelease (2) uses the Input System release threshold to filter pinch jitter.
        public string Interaction => isHand ? "Press(behavior=2,pressPoint=0.8)" : null;

        public bool IsPressed(bool wasPressed)
        {
            var threshold = isHand ? .8f : InputSystem.settings.defaultButtonPressPoint;
            if (isHand && wasPressed)
                return select.ReadValue() > threshold * InputSystem.settings.buttonReleaseThreshold;
            return select.ReadValue() >= threshold;
        }

        public bool Matches(bool left)
        {
            var usage = left ? CommonUsages.LeftHand : CommonUsages.RightHand;
            foreach (var value in device.usages)
                if (value == usage) return true;
            return false;
        }
    }
}
