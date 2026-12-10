using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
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
            [NonSerialized] public AuthXRPointerSource source;
            [NonSerialized] public bool armed;
            [NonSerialized] public bool pressed;
            [NonSerialized] public Selectable pressedTarget;
        }

        [SerializeField] private Hand[] hands;
        internal static Func<IAuthHandInput> CreateHandInput;
        private IAuthHandInput handInput;
        private readonly List<AuthXRPointerSource> sources = new List<AuthXRPointerSource>();
        private bool devicesChanged;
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
            handInput = CreateHandInput?.Invoke();
            if (restoreModule) module.enabled = true;
            devicesChanged = true;
            RefreshDevices(true);
        }

        private void DeviceChanged(InputDevice device, InputDeviceChange change)
        { if (device is TrackedDevice) devicesChanged = true; }

        private void Update()
        {
            handInput?.Poll();
            RefreshDevices(false);
        }

        private AuthXRPointerSource FindSource(bool left)
        {
            var preferred = handInput?.PreferredHand(left);
            AuthXRPointerSource hand = null, controller = null;
            foreach (var source in sources)
            {
                if (!source.Matches(left)) continue;
                // One pointer per side even when the runtime publishes both layouts.
                if (source.device == preferred) return source.Tracked ? source : null;
                if (!source.Tracked) continue;
                if (!source.isHand) controller ??= source;
                else if (hand == null || (!hand.Ready && source.Ready)) hand = source;
            }
            return controller ?? hand;
        }

        private void RefreshDevices(bool force)
        {
            if (ownedActions == null || hands == null) return;
            if (devicesChanged)
            {
                devicesChanged = false;
                sources.Clear();
                foreach (var device in InputSystem.devices)
                {
                    if (!(device is TrackedDevice tracked)) continue;
                    var source = new AuthXRPointerSource(tracked);
                    if (source.Supported) sources.Add(source);
                }
            }
            var changed = force;
            foreach (var hand in hands)
            {
                var source = FindSource(hand.left);
                var same = !force && hand.source?.device == source?.device;
                // Never inherit a held pinch/trigger on handoff, tracking recovery or scene entry.
                var armed = source != null && source.Ready && ((same && hand.armed) || source.Released);
                changed |= !same || hand.armed != armed;
                hand.source = source;
                hand.armed = armed;
            }
            if (!changed) return;
            var wasEnabled = module.enabled;
            CancelPresses();
            module.enabled = false;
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
                var source = hand.source;
                if (source == null) continue;
                position.AddBinding(source.position.path);
                rotation.AddBinding(source.rotation.path);
                // ResetPointers also canceled any press on the opposite side.
                hand.armed &= source.Released;
                if (hand.armed)
                    click.AddBinding(source.select.path, groups: "XR", interactions: source.Interaction);
            }
            module.enabled = wasEnabled;
        }

        private void LateUpdate()
        {
            if (ownedActions == null || hands == null) return;
            foreach (var hand in hands)
            {
                var source = hand.source;
                var active = source != null && source.Tracked;
                hand.controller.gameObject.SetActive(active && !source.isHand);
                hand.ray.enabled = active;
                hand.cursor.gameObject.SetActive(false);
                if (!active) continue;
                var origin = module.xrTrackingOrigin;
                var position = source.position.ReadValue();
                var rotation = source.rotation.ReadValue();
                if (origin != null) { position = origin.TransformPoint(position); rotation = origin.rotation * rotation; }
                if (!source.isHand)
                {
                    var bodyPosition = source.device.devicePosition.ReadValue();
                    var bodyRotation = source.device.deviceRotation.ReadValue();
                    if (origin != null) { bodyPosition = origin.TransformPoint(bodyPosition); bodyRotation = origin.rotation * bodyRotation; }
                    hand.controller.SetPositionAndRotation(bodyPosition, bodyRotation);
                }
                var forward = rotation * Vector3.forward;
                var end = position + forward * Distance;
                Selectable target = null;
                // Reuse the actual input module hit: visual targeting and click targeting cannot diverge.
                var hit = module.GetLastRaycastResult(source.device.deviceId);
                var found = hit.gameObject != null && hit.gameObject.scene == gameObject.scene && hit.distance <= Distance;
                if (found)
                {
                    end = hit.worldPosition;
                    target = hit.gameObject.GetComponentInParent<Selectable>();
                }
                var interactive = hand.armed && target != null && target.IsActive() && target.IsInteractable();
                var pressed = hand.armed && source.IsPressed(hand.pressed);
                if (pressed && !hand.pressed) hand.pressedTarget = interactive ? target : null;
                if (!pressed) hand.pressedTarget = null;
                hand.pressed = pressed;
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

        private void CancelPresses()
        {
            // ResetPointers sends exit but no pointer-up. Release the original button's tint
            // without dispatching a click, even if the ray has moved off it since press.
            if (hands == null) return;
            foreach (var hand in hands)
            {
                if (hand.pressedTarget != null)
                    hand.pressedTarget.OnPointerUp(new PointerEventData(EventSystem.current)
                        { button = PointerEventData.InputButton.Left });
                hand.pressedTarget = null;
                hand.pressed = false;
            }
        }

        private void OnDisable()
        {
            InputSystem.onDeviceChange -= DeviceChanged;
            CancelPresses();
            if (module != null) { restoreModule = module.enabled; module.enabled = false; }
            if (ownedActions != null) ownedActions.Disable();
            handInput?.Dispose();
            handInput = null;
            sources.Clear();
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
