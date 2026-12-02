using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ClassLink.Unity.Auth;
using ClassLink.Unity.Auth.Editor;
using ClassLink.Unity.Auth.UGUI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class UGUIValidationTests
{
    [Test]
    public void AuthPrefabHasWorldSpaceGeometryAndLocalDesignResources()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuthUIAuthoring.PrefabPath);
        Assert.That(prefab, Is.Not.Null);
        Assert.That(prefab.GetComponent<Canvas>().renderMode, Is.EqualTo(RenderMode.WorldSpace));
        Assert.That(prefab.GetComponent<TrackedDeviceRaycaster>(), Is.Not.Null);
        Assert.That(prefab.GetComponent<AuthVRCanvasPlacement>(), Is.Not.Null);
        Assert.That(prefab.GetComponent<RectTransform>().sizeDelta, Is.EqualTo(new Vector2(1920, 1080)));
        Assert.That(prefab.transform.localScale.x, Is.EqualTo(.0025f).Within(.00001f));
        Assert.That(prefab.transform.position.z, Is.EqualTo(3).Within(.0001f));
        var marks = prefab.GetComponentsInChildren<Image>(true);
        Assert.That(marks.Length, Is.EqualTo(2));
        foreach (var mark in marks)
        {
            Assert.That(mark.sprite, Is.Not.Null);
            Assert.That(mark.sprite.texture.width, Is.EqualTo(72));
            var layout = mark.GetComponent<LayoutElement>();
            Assert.That(layout.preferredWidth, Is.EqualTo(72));
            Assert.That(layout.preferredHeight, Is.EqualTo(72));
        }
        foreach (var text in prefab.GetComponentsInChildren<Text>(true))
        {
            Assert.That(text.font, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(text.font), Does.StartWith(AuthUIAuthoring.Root + "/Fonts/NotoSansKR"));
        }
        Assert.That(prefab.transform.Find("Entry/Code input").childCount, Is.EqualTo(6));
        foreach (var shape in prefab.GetComponentsInChildren<AuthRoundedGraphic>(true))
            Assert.That(shape.GetComponent<CanvasRenderer>(), Is.Not.Null);
    }

    [Test]
    public void AuthSceneBindsWorldCanvasToStereoCameraAndEventSystem()
    {
        var existing = SceneManager.GetSceneByPath(AuthSetup.AuthScenePath);
        var opened = !existing.isLoaded;
        var scene = opened ? EditorSceneManager.OpenScene(AuthSetup.AuthScenePath, OpenSceneMode.Additive) : existing;
        try
        {
            var roots = scene.GetRootGameObjects();
            var canvas = roots.Select(root => root.GetComponent<Canvas>()).Single(value => value != null);
            Assert.That(canvas.worldCamera, Is.Not.Null);
            Assert.That(canvas.worldCamera.stereoTargetEye, Is.EqualTo(StereoTargetEyeMask.Both));
            Assert.That(canvas.worldCamera.gameObject.scene, Is.EqualTo(scene));
            var pose = canvas.worldCamera.GetComponent<TrackedPoseDriver>();
            Assert.That(pose, Is.Not.Null);
            Assert.That(pose.ignoreTrackingState, Is.False);
            foreach (var action in new[] { pose.positionInput, pose.rotationInput, pose.trackingStateInput })
            {
                Assert.That(action.reference, Is.Null, "Head actions must be owned and enabled by the pose driver.");
                Assert.That(action.action.bindings.Count, Is.EqualTo(1));
            }
            var events = roots.Select(root => root.GetComponent<EventSystem>()).Single(value => value != null);
            Assert.That(events.GetComponents<BaseInputModule>().Length, Is.EqualTo(1));
            Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)).Count(value => value is IAuthUI), Is.EqualTo(1));
        }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }

    [UnityTest]
    public IEnumerator KeypadHelpExitAndPresentationCannotBypassAuthentication()
    {
        yield return new EnterPlayMode();
        yield return null;
        var ui = Object.FindFirstObjectByType<AuthUGUIView>();
        Button Button(string label) => ui.GetComponentsInChildren<Button>(true)
            .Single(button => button.GetComponentInChildren<Text>(true).text == label);
        Assert.That(ui.Screen, Is.EqualTo(AuthUIScreen.Entry));
        Assert.That(Button("인증하기").interactable, Is.False);
        Canvas.ForceUpdateCanvases();
        var key = Button("1");
        var canvas = ui.GetComponent<Canvas>();
        var pose = canvas.worldCamera.GetComponent<TrackedPoseDriver>();
        Assert.That(pose.positionInput.action.enabled && pose.rotationInput.action.enabled && pose.trackingStateInput.action.enabled, Is.True);
        var origin = canvas.worldCamera.transform.position;
        var pointer = new ExtendedPointerEventData(EventSystem.current)
        {
            pointerType = UIPointerType.Tracked,
            trackedDevicePosition = origin,
            trackedDeviceOrientation = Quaternion.LookRotation(key.transform.position - origin),
            button = PointerEventData.InputButton.Left
        };
        var hits = new List<RaycastResult>();
        canvas.GetComponent<TrackedDeviceRaycaster>().Raycast(pointer, hits);
        Assert.That(hits.Count, Is.GreaterThan(0));
        Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject), Is.EqualTo(key.gameObject));
        ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
        for (var digit = 2; digit <= 6; digit++) Button(digit.ToString()).onClick.Invoke();
        Assert.That(ui.Code, Is.EqualTo("123456"));
        Assert.That(Button("인증하기").interactable, Is.True);
        Button("삭제").onClick.Invoke();
        Assert.That(ui.Code, Is.EqualTo("12345"));
        Button("초기화").onClick.Invoke();
        Assert.That(ui.Code, Is.Empty);
        Button("인증코드가 없으신가요?").onClick.Invoke();
        Assert.That(ui.Screen, Is.EqualTo(AuthUIScreen.Help));
        ui.ActivateStatusAction();
        Button("앱 종료").onClick.Invoke();
        Assert.That(ui.Screen, Is.EqualTo(AuthUIScreen.ExitConfirmation));
        ui.ActivateStatusAction();
        for (var digit = 1; digit <= 6; digit++) ui.PressDigit(digit);
        Button("인증하기").onClick.Invoke();
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Failed));
        Assert.That(ui.Screen, Is.EqualTo(AuthUIScreen.ServiceUnavailable));
        ui.ShowScreen(AuthUIScreen.OfflineNotice, "남은 오프라인 사용기간: 2일");
        ui.ActivateStatusAction();
        yield return null;
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AuthSetup.AuthScenePath));
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Failed));
        yield return new ExitPlayMode();
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (Application.isPlaying) yield return new ExitPlayMode();
    }
}
