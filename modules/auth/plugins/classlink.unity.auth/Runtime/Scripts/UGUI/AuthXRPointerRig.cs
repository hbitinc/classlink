using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;

namespace ClassLink.Unity.Auth.UGUI
{
    // Scene-owned UI input and visuals. Never initializes XR or modifies the project's input asset.
    [AddComponentMenu(""), DefaultExecutionOrder(-1000), RequireComponent(typeof(InputSystemUIInputModule))]
    public sealed class AuthXRPointerRig : MonoBehaviour
    {
        [Serializable]
        private sealed class Hand
        {
            public bool left;
            public Transform controller;
            public LineRenderer ray;
            public Transform cursor;
            public Renderer body;
            [NonSerialized] public XRController device;
            [NonSerialized] public Vector3Control position;
            [NonSerialized] public QuaternionControl rotation;
            [NonSerialized] public AxisControl trigger;
            [NonSerialized] public bool tracked;
        }

        [SerializeField] private Hand[] hands;
        private InputSystemUIInputModule module;
        private InputActionAsset ownedActions;
        private bool restoreModule;
        private MaterialPropertyBlock tint;
        private const float Distance = 8;

        private void Awake()
        {
            module = GetComponent<InputSystemUIInputModule>();
            if (module.actionsAsset == null) { Debug.LogError("ClassLink: UI input actions are missing."); enabled = false; return; }
            ownedActions = Instantiate(module.actionsAsset);
            ownedActions.name = gameObject.scene.name + " private UI actions";
            // Set flags before assigning: the UI module immediately enables assigned actions.
            ownedActions.FindAction("UI/TrackedDevicePosition", true).wantsInitialStateCheck = true;
            ownedActions.FindAction("UI/TrackedDeviceOrientation", true).wantsInitialStateCheck = true;
            ownedActions.FindAction("UI/Click", true).wantsInitialStateCheck = false;
            // A mouse's initial state must not discard a stationary XR pointer at scene handoff.
            module.pointerBehavior = UIPointerBehavior.AllPointersAsIs;
            module.actionsAsset = ownedActions;
            tint = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            if (ownedActions == null) return;
            InputSystem.onDeviceChange += DeviceChanged;
            if (restoreModule) module.enabled = true;
            RefreshDevices(true);
        }

        private void DeviceChanged(InputDevice device, InputDeviceChange change)
        { if (device is XRController) RefreshDevices(true); }

        private void Update() => RefreshDevices(false);

        private void RefreshDevices(bool force)
        {
            if (ownedActions == null || hands == null) return;
            var changed = force;
            foreach (var hand in hands)
            {
                var device = hand.left ? XRController.leftHand : XRController.rightHand;
                var tracked = device != null && device.added && device.isTracked.ReadValue() > .5f;
                changed |= hand.device != device || hand.tracked != tracked;
                hand.device = device; hand.tracked = tracked;
                // OpenXR exposes the aim pose; the Oculus XR layout exposes the generic device pose.
                hand.position = device?.TryGetChildControl<Vector3Control>("pointerPosition") ?? device?.devicePosition;
                hand.rotation = device?.TryGetChildControl<QuaternionControl>("pointerRotation") ?? device?.deviceRotation;
                hand.trigger = device?.TryGetChildControl<AxisControl>("trigger") ?? device?.TryGetChildControl<ButtonControl>("triggerPressed");
            }
            if (!changed) return;
            var wasEnabled = module.enabled;
            module.enabled = false; // Also releases stale hover/press state on disconnect or tracking loss.
            ownedActions.Disable();
            var position = module.trackedDevicePosition.action;
            var rotation = module.trackedDeviceOrientation.action;
            var click = module.leftClick.action;
            for (var i = position.bindings.Count - 1; i >= 0; i--) position.ChangeBinding(i).Erase();
            for (var i = rotation.bindings.Count - 1; i >= 0; i--) rotation.ChangeBinding(i).Erase();
            for (var i = click.bindings.Count - 1; i >= 0; i--)
                if (click.bindings[i].groups?.Contains("XR") == true || click.bindings[i].path?.Contains("<XRController>") == true) click.ChangeBinding(i).Erase();
            foreach (var hand in hands)
            {
                if (!hand.tracked || hand.position == null || hand.rotation == null || hand.trigger == null) continue;
                position.AddBinding(hand.position.path);
                rotation.AddBinding(hand.rotation.path);
                click.AddBinding(hand.trigger.path, groups: "XR");
            }
            module.enabled = wasEnabled;
        }

        private void LateUpdate()
        {
            if (ownedActions == null || hands == null) return;
            foreach (var hand in hands)
            {
                var active = hand.tracked && hand.position != null && hand.rotation != null;
                hand.controller.gameObject.SetActive(active);
                hand.ray.enabled = active;
                hand.cursor.gameObject.SetActive(false);
                if (!active) continue;
                var origin = module.xrTrackingOrigin;
                var position = hand.position.ReadValue();
                var rotation = hand.rotation.ReadValue();
                if (origin != null) { position = origin.TransformPoint(position); rotation = origin.rotation * rotation; }
                var bodyPosition = hand.device.devicePosition.ReadValue();
                var bodyRotation = hand.device.deviceRotation.ReadValue();
                if (origin != null) { bodyPosition = origin.TransformPoint(bodyPosition); bodyRotation = origin.rotation * bodyRotation; }
                hand.controller.SetPositionAndRotation(bodyPosition, bodyRotation);
                var forward = rotation * Vector3.forward;
                var end = position + forward * Distance;
                Selectable target = null;
                // Reuse the actual input module hit: visual targeting and click targeting cannot diverge.
                var hit = module.GetLastRaycastResult(hand.device.deviceId);
                var found = hit.gameObject != null && hit.gameObject.scene == gameObject.scene && hit.distance <= Distance;
                if (found)
                {
                    end = hit.worldPosition;
                    target = hit.gameObject.GetComponentInParent<Selectable>();
                }
                var interactive = target != null && target.IsActive() && target.IsInteractable();
                var pressed = hand.trigger != null && hand.trigger.ReadValue() >= .5f;
                var handColor = hand.left ? new Color(.4f, .7f, 1) : new Color(1, .6f, .3f);
                var color = pressed ? new Color(1, .9f, .2f) : interactive ? new Color(.35f, 1, .72f) : handColor;
                tint.SetColor("_Color", handColor);
                hand.body.SetPropertyBlock(tint);
                hand.ray.startColor = hand.ray.endColor = color;
                hand.ray.SetPosition(0, position); hand.ray.SetPosition(1, end);
                if (found)
                {
                    hand.cursor.gameObject.SetActive(true);
                    hand.cursor.position = end - forward * .008f;
                    hand.cursor.localScale = Vector3.one * Mathf.Clamp(Vector3.Distance(position, end) * .006f, .008f, .035f);
                    tint.SetColor("_Color", color);
                    hand.cursor.GetComponent<Renderer>().SetPropertyBlock(tint);
                }
            }
        }

        private void OnDisable()
        {
            InputSystem.onDeviceChange -= DeviceChanged;
            if (module != null) { restoreModule = module.enabled; module.enabled = false; }
            if (ownedActions != null) ownedActions.Disable();
            if (hands == null) return;
            foreach (var hand in hands)
            {
                hand.controller.gameObject.SetActive(false);
                hand.ray.enabled = false;
                hand.cursor.gameObject.SetActive(false);
            }
        }

        private void OnDestroy() { if (ownedActions != null) Destroy(ownedActions); }
    }
}
