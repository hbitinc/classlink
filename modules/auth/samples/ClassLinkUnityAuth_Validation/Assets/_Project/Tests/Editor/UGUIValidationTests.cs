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
        Assert.That(prefab.GetComponent<Canvas>().enabled, Is.False, "The authored auth UI must start hidden.");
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
        var power = prefab.GetComponentInChildren<AuthPowerGraphic>(true);
        Assert.That(power, Is.Not.Null);
        Assert.That(power.rectTransform.sizeDelta, Is.EqualTo(new Vector2(24,24)));
        Assert.That(power.raycastTarget, Is.False, "The decorative icon must not intercept the exit button.");
        Assert.That(power.transform.parent.GetComponent<Button>(), Is.Not.Null);
        Assert.That(power.transform.parent.GetComponent<AuthRoundedGraphic>().raycastTarget, Is.True);
        var entry = prefab.transform.Find("Entry");
        Assert.That(entry.Find("Authentication error").GetSiblingIndex(), Is.GreaterThan(entry.Find("Code input").GetSiblingIndex()));
        Assert.That(entry.Find("Authentication error").GetSiblingIndex(), Is.LessThan(entry.Find("Numeric keypad").GetSiblingIndex()));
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
    public IEnumerator NewFlowLabelsInlineFailureAndExitCannotBypassAuthentication()
    {
        yield return new EnterPlayMode(); yield return null;
        var controller = Object.FindFirstObjectByType<AuthSceneController>();
        var platform = new ValidationEnvironment(); var store = new ValidationMemoryStore();
        var setup = controller.ConfigureForValidation(new UnconfiguredAuthBackend(),store,platform);
        Assert.That(setup.IsCompleted, Is.True);
        var ui = Object.FindFirstObjectByType<AuthUGUIView>();
        Button Button(string label) => ui.GetComponentsInChildren<Button>(true).Single(button => button.GetComponentInChildren<Text>(true).text == label);
        Assert.That(ui.Screen, Is.EqualTo(AuthScreen.Entry));
        Assert.That(Button("인증하기").interactable, Is.False);
        Assert.That(ui.GetComponentsInChildren<Text>(true).Any(text => text.text == "인증코드가 없으신가요?"), Is.False);
        Assert.That(ui.transform.Find("Entry/Exit").childCount, Is.EqualTo(1));
        for (var digit = 1; digit <= 6; digit++) Button(digit.ToString()).onClick.Invoke();
        Assert.That(ui.Code, Is.EqualTo("123456")); Button("삭제").onClick.Invoke(); Assert.That(ui.Code, Is.EqualTo("12345"));
        Button("초기화").onClick.Invoke(); Assert.That(ui.Code, Is.Empty);
        for (var digit = 1; digit <= 6; digit++) ui.PressDigit(digit);
        Button("인증하기").onClick.Invoke();
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Failed));
        Assert.That(ui.Screen, Is.EqualTo(AuthScreen.Entry)); Assert.That(ui.Code, Is.EqualTo("123456"));
        var error = ui.transform.Find("Entry/Authentication error");
        Assert.That(error.gameObject.activeSelf, Is.True);
        Assert.That(error.GetComponent<Graphic>().color, Is.EqualTo(Color.black));
        Assert.That(error.GetComponentInChildren<Text>().supportRichText, Is.False);
        var deadline = Time.realtimeSinceStartup + 2.2f;
        while (Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(error.gameObject.activeSelf, Is.False); Assert.That(ui.Code, Is.EqualTo("123456"));
        Assert.That(Button("인증하기").interactable, Is.True);
        ui.Present(new AuthPresentation(AuthState.Authenticated,AuthScreen.OfflineNotice,AuthAction.Continue,remainingOfflineDays:2));
        ui.ActivateStatusAction(); yield return null;
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(AuthSetup.AuthScenePath));
        Assert.That(AuthStateManager.Instance.State, Is.EqualTo(AuthState.Failed));
        ui.Present(AuthStateManager.Instance.Presentation); Button("앱 종료").onClick.Invoke();
        Assert.That(ui.Screen, Is.EqualTo(AuthScreen.ExitConfirmation)); Assert.That(Button("확인"), Is.Not.Null);
        ui.ActivateStatusAction(); Assert.That(platform.QuitCount, Is.EqualTo(1));
        var now = platform.UtcNow;
        store.Record = new AuthLocalRecord("123456",platform.DeviceId,new AuthGrant(now.AddDays(-10),now.AddDays(10),1));
        setup = controller.ConfigureForValidation(new ExpiredBackend(),store,platform); Assert.That(setup.IsCompleted, Is.True);
        Assert.That(ui.Screen, Is.EqualTo(AuthScreen.SubscriptionExpired)); Assert.That(Button("새 인증코드 입력"), Is.Not.Null);
        Assert.That(ui.transform.Find("Status/Status panel/Body").GetComponent<Text>().text, Is.EqualTo("콘텐츠 사용기간이 종료되었습니다."));
        ui.ActivateStatusAction(); Assert.That(ui.Screen, Is.EqualTo(AuthScreen.Entry)); Assert.That(ui.Code, Is.Empty);
        store.Record = new AuthLocalRecord("123456",platform.DeviceId,new AuthGrant(now.AddDays(-10),now.AddDays(10),1));
        setup = controller.ConfigureForValidation(new UnconfiguredAuthBackend(),store,platform); Assert.That(setup.IsCompleted, Is.True);
        Assert.That(ui.Screen, Is.EqualTo(AuthScreen.Help)); Assert.That(Button("종료하기"), Is.Not.Null);
        Assert.That(ui.transform.Find("Status/Status panel/Body").GetComponent<Text>().text, Is.EqualTo("클래스링크에 문의해주시기 바랍니다."));
        var contact = ui.transform.Find("Status/Status panel/Detail").GetComponent<Text>();
        Assert.That(contact.text, Is.EqualTo("Mail. class_link@naver.com / Tel. 010-8076-4199"));
        Assert.That(contact.gameObject.activeInHierarchy, Is.True);
        ui.ActivateStatusAction(); Assert.That(ui.Screen, Is.EqualTo(AuthScreen.ExitConfirmation));
        ui.ActivateStatusAction(); Assert.That(platform.QuitCount, Is.EqualTo(2));
        yield return new ExitPlayMode();
    }
    private sealed class ExpiredBackend : IAuthBackend
    {
        public System.Threading.Tasks.Task<AuthStatusResponse> GetAuthStatusAsync(AuthRequest request,System.Threading.CancellationToken token)
            => System.Threading.Tasks.Task.FromResult(AuthStatusResponse.Success(AuthStatus.Expired));
        public System.Threading.Tasks.Task<SetAuthResponse> SetAuthAsync(AuthRequest request,System.Threading.CancellationToken token)
            => new UnconfiguredAuthBackend().SetAuthAsync(request,token);
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (Application.isPlaying) yield return new ExitPlayMode();
    }
}
