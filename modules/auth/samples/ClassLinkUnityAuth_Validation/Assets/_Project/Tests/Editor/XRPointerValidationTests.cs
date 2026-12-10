using System.Collections;
using System.Linq;
using System.IO;
using ClassLink.Unity.Auth;
using ClassLink.Unity.Auth.Editor;
using ClassLink.Unity.Auth.Oculus;
using ClassLink.Unity.Auth.UGUI;
using ClassLink.Unity.Auth.Validation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class XRPointerValidationTests
{
    private XRController device;
    private TrackedDevice hand;
    private float pinch;
    private bool handTracked, aimTracked, pinchReady;
    private bool useAim;
    private bool sampleTracked;
    private float sampleTrigger;
    private Vector3 samplePosition;
    private Quaternion sampleRotation = Quaternion.identity;
    private InputSettings.BackgroundBehavior previousBackground;
    private bool changedBackground;
    private InputSettings.EditorInputBehaviorInPlayMode previousEditorInput;
    private const string BackendPath = "Assets/_Project/Demo/ValidationDemoBackend.asset";

    [Test]
    public void MissingOculusEntryPointDisablesOnlyTheOptionalAdapter()
    {
        var calls = 0;
        using (var adapter = new OculusHandInput(null, () =>
               { calls++; throw new System.EntryPointNotFoundException(); }))
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Oculus hand input unavailable"));
            adapter.Poll();
            adapter.Poll();
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(adapter.PreferredHand(true), Is.Null);
            Assert.That(adapter.PreferredHand(false), Is.Null);
        }
    }

    [UnityTest]
    public IEnumerator OculusNativeHandsDriveTheRealKeypadAndReleaseTheirDevices()
    {
        yield return new EnterPlayMode();
        yield return null;
        // Create native callback fixtures after Unity's play-mode domain reload.
        yield return ExerciseOculusHands();
        RestoreBackground();
        yield return new ExitPlayMode();
    }

    private IEnumerator ExerciseOculusHands()
    {
        var entry = Object.FindFirstObjectByType<AuthSceneController>();
        Assert.That(entry.ConfigureForValidation(new UnconfiguredAuthBackend(), new ValidationMemoryStore(),
            new ValidationEnvironment()).IsCompleted, Is.True);
        var rig = Object.FindFirstObjectByType<AuthXRPointerRig>();
        var ui = Object.FindFirstObjectByType<AuthUGUIView>();
        var key = ui.GetComponentsInChildren<Button>(true).Single(button => button.name == "4");
        Aim(key.transform.position, Vector3.zero);
        AddController(true);
        var side = 1;
        var status = 3;
        var pinches = 0;
        var connected = 0x40;
        int Read(int step, int which, out OculusHandInput.HandState sample)
        {
            sample = new OculusHandInput.HandState
            {
                status = status, pinches = pinches,
                position = new Vector3(samplePosition.x, samplePosition.y, -samplePosition.z),
                orientation = new Quaternion(-sampleRotation.x, -sampleRotation.y, sampleRotation.z, sampleRotation.w)
            };
            return step == -1 && which == side ? 0 : -1;
        }
        rig.enabled = false;
        var adapter = new OculusHandInput(Read, () => connected);
        AuthXRPointerRig.CreateHandInput = () => adapter;
        rig.enabled = true;
        AuthXRPointerRig.CreateHandInput = null;
        yield return Frames(5);
        var right = adapter.PreferredHand(false);
        Assert.That(right, Is.Not.Null);
        Assert.That(rig.transform.Find("Right Controller").gameObject.activeSelf, Is.False);
        Assert.That(rig.GetComponent<InputSystemUIInputModule>().GetLastRaycastResult(right.deviceId).gameObject, Is.Not.Null);
        pinches = 2; yield return Frames(3);
        pinches = 0; yield return Frames(3);
        Assert.That(ui.Code, Is.EqualTo("4"), "Native index pinch should select through UGUI.");
        pinches = 2; yield return Frames(3);
        status = 3 | 64; yield return Frames(3);
        status = 3; yield return Frames(3);
        pinches = 0; yield return Frames(3);
        Assert.That(ui.Code, Is.EqualTo("4"), "System gestures and recovery must not click.");
        connected = 2;
        side = -1;
        yield return Frames(4);
        yield return Click();
        Assert.That(ui.Code, Is.EqualTo("44"), "Touch controller should resume.");
        connected = 0x20;
        side = 0;
        sampleTracked = false;
        yield return Frames(5);
        var left = adapter.PreferredHand(true);
        Assert.That(left, Is.Not.Null);
        pinches = 2; yield return Frames(3);
        pinches = 0; yield return Frames(3);
        Assert.That(ui.Code, Is.EqualTo("444"));
        rig.enabled = false;
        Assert.That(left.added || right.added, Is.False);
        Assert.That(device.added, Is.True, "The host's controller must survive adapter teardown.");
    }

    [UnityTest]
    public IEnumerator OpenXRAimPoseClicksAndDemoTransitionReplaceTheEntireRig()
    {
        yield return new EnterPlayMode();
        yield return null;
        var setup = Object.FindFirstObjectByType<AuthSceneController>().ConfigureForValidation(
            AssetDatabase.LoadAssetAtPath<AuthBackendProvider>(BackendPath),new ValidationMemoryStore(),new ValidationEnvironment());
        Assert.That(setup.IsCompleted, Is.True);
        var authCamera = Camera.main;
        var authRig = Object.FindFirstObjectByType<AuthXRPointerRig>();
        var authModule = authRig.GetComponent<InputSystemUIInputModule>();
        var ownedActions = authModule.actionsAsset;
        Assert.That(AssetDatabase.GetAssetPath(ownedActions), Is.Empty, "The rig must use a private input asset.");
        var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AuthUIAuthoring.Root + "/Input/AuthUI.inputactions");
        var sourceBindings = source.ToJson();
        var ui = Object.FindFirstObjectByType<AuthUGUIView>();
        AddController(true);
        yield return Frames(4);
        var key = ui.GetComponentsInChildren<Button>(true).Single(button => button.name == "1");
        Aim(key.transform.position, Vector3.zero);
        yield return Frames(4);
        Assert.That(authModule.GetLastRaycastResult(device.deviceId).gameObject, Is.Not.Null);
        Assert.That(authRig.GetComponentsInChildren<LineRenderer>(true).Count(line => line.enabled), Is.EqualTo(1));
        Capture(authCamera, "AuthPointer");
        yield return Click();
        Assert.That(ui.Code, Is.EqualTo("1"), "Input System must deliver the actual XR trigger event to UGUI.");
        ui.ClearCode();
        for (var i = 0; i < 6; i++) ui.PressDigit(0);
        var submit = ui.GetComponentsInChildren<Button>(true).Single(button => button.name == "인증하기");
        Aim(submit.transform.position, Vector3.zero);
        yield return Frames(3);
        yield return Click();
        Assert.That(ui.Screen, Is.EqualTo(AuthScreen.Success));
        Assert.That(SceneManager.GetActiveScene().buildIndex, Is.EqualTo(0));
        var start = ui.GetComponentsInChildren<Button>(true).Single(button => button.name == "잠시만 기다려 주세요");
        Aim(start.transform.position,Vector3.zero); yield return Frames(3); yield return Click();
        var deadline = Time.realtimeSinceStartup + 10;
        while (SceneManager.GetActiveScene().buildIndex != 1 && Time.realtimeSinceStartup < deadline) yield return null;
        yield return Frames(4);
        Assert.That(SceneManager.GetActiveScene().buildIndex, Is.EqualTo(1));
        Assert.That(authCamera == null && authRig == null && authModule == null && ownedActions == null, Is.True);
        Assert.That(Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        Assert.That(Object.FindObjectsByType<AuthXRPointerRig>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        Assert.That(Object.FindObjectsByType<AuthSceneController>(FindObjectsSortMode.None), Is.Empty);
        Assert.That(Object.FindObjectsByType<AuthStateManager>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Authenticated));
        var main = Object.FindFirstObjectByType<ValidationMainRig>();
        Assert.That(main, Is.Not.Null);
        Assert.That(main.ClickCount, Is.Zero);
        Assert.That(device.added, Is.True, "Virtual controller survived scene load");
        Assert.That(device.enabled, Is.True, "Virtual controller enabled after scene load");
        Assert.That(XRController.rightHand, Is.SameAs(device));
        var mainButton = main.GetComponentInChildren<Button>();
        Capture(Camera.main, "MainRig");
        var mainModule = Object.FindFirstObjectByType<InputSystemUIInputModule>();
        var origin = mainModule.xrTrackingOrigin;
        Aim(mainButton.transform.position, origin != null ? origin.position : Vector3.zero);
        yield return Frames(4);
        Capture(Camera.main, "MainRig");
        var hit = mainModule.GetLastRaycastResult(device.deviceId);
        Assert.That(hit.gameObject != null ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject) : null,
            Is.EqualTo(mainButton.gameObject), "The main rig must acquire a stationary controller pose after scene handoff.");
        yield return Click();
        Assert.That(main.ClickCount, Is.EqualTo(1), "The new scene must handle its own XR input.");
        Capture(Camera.main, "MainRig");
        Assert.That(source.ToJson(), Is.EqualTo(sourceBindings), "Runtime bindings must not modify the source asset.");
        RestoreBackground();
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator GenericOculusPoseFallbackStopsInputWhenTrackingIsLost()
    {
        yield return new EnterPlayMode();
        yield return null;
        var setup = Object.FindFirstObjectByType<AuthSceneController>().ConfigureForValidation(
            new UnconfiguredAuthBackend(),new ValidationMemoryStore(),new ValidationEnvironment());
        Assert.That(setup.IsCompleted, Is.True);
        AddController(false);
        yield return Frames(4);
        var rig = Object.FindFirstObjectByType<AuthXRPointerRig>();
        var ui = Object.FindFirstObjectByType<AuthUGUIView>();
        var key = ui.GetComponentsInChildren<Button>(true).Single(button => button.name == "2");
        Aim(key.transform.position, Vector3.zero);
        yield return Frames(4);
        yield return Click();
        Assert.That(ui.Code, Is.EqualTo("2"));
        sampleTracked = false;
        yield return Frames(4);
        Assert.That(rig.GetComponentsInChildren<LineRenderer>(true).All(line => !line.enabled), Is.True);
        yield return Click();
        Assert.That(ui.Code, Is.EqualTo("2"), "An untracked controller must not click an invisible target.");
        sampleTracked = true;
        yield return Frames(4);
        yield return Click();
        Assert.That(ui.Code, Is.EqualTo("22"), "Input must resume when the same controller is tracked again.");
        RestoreBackground();
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator PinchRequiresReleaseAfterTrackingLossAndSharesOnePointerWithController()
    {
        yield return new EnterPlayMode();
        yield return null;
        var entry = Object.FindFirstObjectByType<AuthSceneController>();
        Assert.That(entry.ConfigureForValidation(new UnconfiguredAuthBackend(), new ValidationMemoryStore(),
            new ValidationEnvironment()).IsCompleted, Is.True);
        var rig = Object.FindFirstObjectByType<AuthXRPointerRig>();
        var ui = Object.FindFirstObjectByType<AuthUGUIView>();
        var key = ui.GetComponentsInChildren<Button>(true).Single(button => button.name == "3");
        Aim(key.transform.position, Vector3.zero);
        AddController(true);
        AddHand(false);
        yield return Frames(5);
        Assert.That(rig.GetComponentsInChildren<LineRenderer>(true).Count(ray => ray.enabled), Is.EqualTo(1));
        pinch = 1;
        yield return Click();
        Assert.That(ui.Code, Is.EqualTo("3"), "Controller takes precedence over the same hand.");
        sampleTracked = false;
        yield return Frames(4);
        Assert.That(rig.transform.Find("Right Controller").gameObject.activeSelf, Is.False);
        Assert.That(rig.GetComponent<InputSystemUIInputModule>().GetLastRaycastResult(hand.deviceId).gameObject, Is.Not.Null);
        yield return Pinch(.91f, 0);
        Assert.That(ui.Code, Is.EqualTo("3"), "A held pinch cannot transfer to a new pointer.");
        yield return Pinch(.9f, .71f, .87f, .4f, 0);
        Assert.That(ui.Code, Is.EqualTo("33"), "A noisy analog pinch must count only once.");
        yield return Pinch(1);
        aimTracked = false; // Grip remains tracked while the pointing pose becomes invalid.
        yield return Frames(3);
        Assert.That(rig.GetComponentsInChildren<LineRenderer>(true).All(ray => !ray.enabled), Is.True);
        var fadeEnd = Time.realtimeSinceStartup + key.colors.fadeDuration + .05f;
        while (Time.realtimeSinceStartup < fadeEnd) yield return null;
        Assert.That(key.targetGraphic.canvasRenderer.GetColor().b, Is.GreaterThan(.9f));
        aimTracked = true;
        yield return Frames(4);
        yield return Pinch(.95f, 0);
        pinchReady = false;
        yield return Frames(3);
        yield return Pinch(1, 0);
        Assert.That(ui.Code, Is.EqualTo("33"));
        pinchReady = true;
        yield return Frames(4);
        yield return Pinch(1, 0);
        Assert.That(ui.Code, Is.EqualTo("333"));
        handTracked = false;
        yield return Frames(3);
        Assert.That(rig.GetComponentsInChildren<LineRenderer>(true).All(ray => !ray.enabled), Is.True);
        sampleTracked = true;
        yield return Frames(4);
        yield return Click();
        Assert.That(ui.Code, Is.EqualTo("3333"));
        RestoreBackground();
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator LeftHandAuthenticatesAndHeldPinchCannotClickThroughSceneChange()
    {
        yield return new EnterPlayMode();
        yield return null;
        var entry = Object.FindFirstObjectByType<AuthSceneController>();
        Assert.That(entry.ConfigureForValidation(AssetDatabase.LoadAssetAtPath<AuthBackendProvider>(BackendPath),
            new ValidationMemoryStore(), new ValidationEnvironment()).IsCompleted, Is.True);
        var ui = Object.FindFirstObjectByType<AuthUGUIView>();
        StartInput();
        AddHand(true);
        Aim(ui.GetComponentsInChildren<Button>(true).Single(button => button.name == "0").transform.position, Vector3.zero);
        yield return Frames(5);
        for (var i = 0; i < 6; i++) yield return Pinch(1, 0);
        Assert.That(ui.Code, Is.EqualTo("000000"));
        Aim(ui.GetComponentsInChildren<Button>(true).Single(button => button.name == "인증하기").transform.position, Vector3.zero);
        yield return Frames(3);
        yield return Pinch(1, 0);
        Assert.That(ui.Screen, Is.EqualTo(AuthScreen.Success));
        yield return Pinch(1);
        ui.ActivateStatusAction(); // Another input initiates the transition while the left hand stays pinched.
        var deadline = Time.realtimeSinceStartup + 10;
        while (SceneManager.GetActiveScene().buildIndex != 1 && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(entry == null, Is.True);
        var main = Object.FindFirstObjectByType<ValidationMainRig>();
        Assert.That(main, Is.Not.Null);
        var module = Object.FindFirstObjectByType<InputSystemUIInputModule>();
        Aim(main.GetComponentInChildren<Button>().transform.position,
            module.xrTrackingOrigin != null ? module.xrTrackingOrigin.position : Vector3.zero);
        yield return Frames(4);
        yield return Pinch(.9f, 0);
        Assert.That(main.ClickCount, Is.Zero);
        yield return Pinch(1, 0);
        Assert.That(main.ClickCount, Is.EqualTo(1));
        RestoreBackground();
        yield return new ExitPlayMode();
    }

    private void StartInput()
    {
        previousBackground = InputSystem.settings.backgroundBehavior;
        previousEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        changedBackground = true;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.onBeforeUpdate += FeedSample;
    }

    private void AddHand(bool left)
    {
        InputSystem.RegisterLayout(@"{""name"":""ClassLinkValidationHand"",""extend"":""XRController"",""controls"":[
            {""name"":""pointer"",""layout"":""Pose""},
            {""name"":""pointerPosition"",""layout"":""Vector3""},{""name"":""pointerRotation"",""layout"":""Quaternion""},
            {""name"":""pinchValue"",""layout"":""Axis""},{""name"":""pinchReady"",""layout"":""Button""}]}");
        hand = (TrackedDevice)InputSystem.AddDevice("ClassLinkValidationHand");
        InputSystem.SetDeviceUsage(hand, left ? UnityEngine.InputSystem.CommonUsages.LeftHand : UnityEngine.InputSystem.CommonUsages.RightHand);
        handTracked = aimTracked = pinchReady = true;
        pinch = 0;
    }

    private IEnumerator Pinch(params float[] values)
    {
        foreach (var value in values) { pinch = value; yield return Frames(3); }
    }

    private void AddController(bool aim)
    {
        StartInput();
        var extras = aim ? ",{\"name\":\"pointerPosition\",\"layout\":\"Vector3\"},{\"name\":\"pointerRotation\",\"layout\":\"Quaternion\"}" : "";
        InputSystem.RegisterLayout("{\"name\":\"ClassLinkValidationController\",\"extend\":\"XRController\",\"controls\":[{\"name\":\"trigger\",\"layout\":\"Axis\"}" + extras + "]}");
        device = (XRController)InputSystem.AddDevice("ClassLinkValidationController");
        InputSystem.SetDeviceUsage(device, UnityEngine.InputSystem.CommonUsages.RightHand);
        useAim = aim;
        sampleTracked = true;
        sampleTrigger = 0;
    }

    private void Aim(Vector3 target, Vector3 origin)
    {
        samplePosition = new Vector3(.1f, -.2f, .1f);
        sampleRotation = Quaternion.LookRotation(target - origin - samplePosition);
    }

    // Model a runtime's continuous device samples in the player update, rather than enqueueing
    // from the EditMode test coroutine (which has a separate Editor input state buffer).
    private void FeedSample()
    {
        if (InputState.currentUpdateType == InputUpdateType.Editor) return;
        if (hand != null && hand.added)
        {
            // Tracking and readiness can share a byte. Send an atomic device sample.
            using (StateEvent.From(hand, out var sample))
            {
                hand.isTracked.WriteValueIntoEvent(handTracked ? 1f : 0f, sample);
                hand.trackingState.WriteValueIntoEvent(handTracked ? 3 : 0, sample);
                hand.GetChildControl<ButtonControl>("pointer/isTracked").WriteValueIntoEvent(aimTracked ? 1f : 0f, sample);
                hand.GetChildControl<Vector3Control>("pointerPosition").WriteValueIntoEvent(samplePosition, sample);
                hand.GetChildControl<QuaternionControl>("pointerRotation").WriteValueIntoEvent(sampleRotation, sample);
                hand.GetChildControl<ButtonControl>("pinchReady").WriteValueIntoEvent(pinchReady ? 1f : 0f, sample);
                hand.GetChildControl<AxisControl>("pinchValue").WriteValueIntoEvent(pinch, sample);
                InputSystem.QueueEvent(sample);
            }
        }
        if (device == null || !device.added) return;
        InputSystem.QueueDeltaStateEvent(device.isTracked, sampleTracked ? (byte)1 : (byte)0);
        InputSystem.QueueDeltaStateEvent(device.trackingState, sampleTracked ? 3 : 0);
        InputSystem.QueueDeltaStateEvent(device.devicePosition, useAim ? new Vector3(-2, -2, -2) : samplePosition);
        InputSystem.QueueDeltaStateEvent(device.deviceRotation, useAim ? Quaternion.Euler(0, 160, 0) : sampleRotation);
        if (useAim)
        {
            InputSystem.QueueDeltaStateEvent(device.GetChildControl<Vector3Control>("pointerPosition"), samplePosition);
            InputSystem.QueueDeltaStateEvent(device.GetChildControl<QuaternionControl>("pointerRotation"), sampleRotation);
        }
        InputSystem.QueueDeltaStateEvent(device.GetChildControl<AxisControl>("trigger"), sampleTrigger);
    }

    private IEnumerator Click()
    {
        sampleTrigger = 1;
        yield return Frames(2);
        sampleTrigger = 0;
        yield return Frames(2);
    }
    private static IEnumerator Frames(int count)
    {
        var target = Time.frameCount + count;
        var deadline = Time.realtimeSinceStartup + 10;
        while (Time.frameCount < target && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(Time.frameCount, Is.GreaterThanOrEqualTo(target), "Player frames must advance during the XR test.");
    }
    private static void Capture(Camera camera, string name)
    {
        Directory.CreateDirectory("Logs/VR");
        var target = new RenderTexture(1920, 1080, 24);
        var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        var previousTarget = camera.targetTexture;
        try
        {
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            pixels.Apply();
            File.WriteAllBytes("Logs/VR/" + name + ".png", pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previous;
            Object.DestroyImmediate(pixels);
            Object.DestroyImmediate(target);
        }
    }

    private void RestoreBackground()
    {
        if (changedBackground)
        {
            InputSystem.settings.backgroundBehavior = previousBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorInput;
        }
        changedBackground = false;
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        InputSystem.onBeforeUpdate -= FeedSample;
        RestoreBackground();
        if (device != null && device.added) InputSystem.RemoveDevice(device);
        if (hand != null && hand.added) InputSystem.RemoveDevice(hand);
        if (Application.isPlaying) yield return new ExitPlayMode();
    }
}
