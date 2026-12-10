using ClassLink.Unity.Auth.Editor;
using ClassLink.Unity.Auth.UGUI;
using ClassLink.Unity.Auth.Validation;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class ValidationSceneAuthoring
{
    public const string MainPath = "Assets/_Project/Scenes/main.unity";
    public static void Build()
    {
        var previous = SceneManager.GetActiveScene();
        var existing = SceneManager.GetSceneByPath(MainPath);
        var opened = !existing.isLoaded;
        var scene = opened ? EditorSceneManager.OpenScene(MainPath, OpenSceneMode.Additive) : existing;
        try
        {
            foreach (var root in scene.GetRootGameObjects()) Object.DestroyImmediate(root);
            var rig = new GameObject("Developer VR Rig", typeof(XROrigin));
            SceneManager.MoveGameObjectToScene(rig, scene);
            var offset = new GameObject("Camera Floor Offset"); offset.transform.SetParent(rig.transform, false);
            offset.transform.localPosition = new Vector3(0, 1.6f, 0);
            var camera = AuthUIAuthoring.CreateCamera(scene);
            camera.name = "Developer HMD Camera";
            camera.transform.SetParent(offset.transform, false);
            camera.backgroundColor = new Color(.025f, .045f, .08f);
            camera.fieldOfView = 60;
            var origin = rig.GetComponent<XROrigin>();
            origin.Camera = camera; origin.CameraFloorOffsetObject = offset; origin.CameraYOffset = 1.6f;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.NotSpecified;
            var input = AuthUIAuthoring.CreateXRInputRig(scene, offset.transform, "Developer Input Rig");
            input.transform.SetParent(rig.transform, false);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Developer room floor";
            SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.localScale = Vector3.one * 1.2f;
            const string floorPath = "Assets/_Project/Scenes/ValidationFloor.mat";
            var floorMaterial = AssetDatabase.LoadAssetAtPath<Material>(floorPath);
            if (floorMaterial == null)
            {
                floorMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Validation Floor", color = new Color(.12f, .16f, .2f) };
                AssetDatabase.CreateAsset(floorMaterial, floorPath);
            }
            floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
            var sun = new GameObject("Developer room light", typeof(Light));
            SceneManager.MoveGameObjectToScene(sun, scene);
            sun.transform.rotation = Quaternion.Euler(45, -30, 0);
            sun.GetComponent<Light>().type = LightType.Directional;
            sun.GetComponent<Light>().intensity = 1;

            var canvasObject = new GameObject("Developer Main UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(TrackedDeviceRaycaster), typeof(AuthVRCanvasPlacement));
            SceneManager.MoveGameObjectToScene(canvasObject, scene);
            canvasObject.transform.position = new Vector3(0, 1.6f, 3);
            canvasObject.transform.localScale = Vector3.one * .0025f;
            canvasObject.GetComponent<RectTransform>().sizeDelta = new Vector2(1500, 860);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = camera; canvas.vertexColorAlwaysGammaSpace = true;
            var trackedRaycaster = canvasObject.GetComponent<TrackedDeviceRaycaster>();
            trackedRaycaster.maxDistance = 8; trackedRaycaster.checkFor3DOcclusion = trackedRaycaster.checkFor2DOcclusion = false;
            var font = AssetDatabase.LoadAssetAtPath<Font>(AuthUIAuthoring.Root + "/Fonts/NotoSansKR-Regular.otf");
            var bold = AssetDatabase.LoadAssetAtPath<Font>(AuthUIAuthoring.Root + "/Fonts/NotoSansKR-Bold.otf");
            var background = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            background.transform.SetParent(canvasObject.transform, false);
            background.GetComponent<RectTransform>().sizeDelta = new Vector2(1500, 860);
            background.GetComponent<Image>().color = new Color(.045f, .09f, .15f, .97f);
            background.GetComponent<Image>().raycastTarget = false;
            Label(canvasObject.transform, bold, "개발사 main 씬", 58, 310, new Color(.35f, 1, .75f));
            Label(canvasObject.transform, font, "인증 화면에서 개발사 VR 리그로 전환되었습니다.", 30, 220, Color.white);
            var status = Label(canvasObject.transform, font, "전환 상태 확인 중", 25, 55, new Color(.7f, .85f, 1));
            status.rectTransform.sizeDelta = new Vector2(1400, 170);
            var buttonObject = new GameObject("Main interaction button", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(canvasObject.transform, false);
            var rect = buttonObject.GetComponent<RectTransform>(); rect.sizeDelta = new Vector2(720, 100); rect.anchoredPosition = new Vector2(0, -115);
            buttonObject.GetComponent<Image>().color = new Color(.1f, .42f, .9f);
            var button = buttonObject.GetComponent<Button>(); button.targetGraphic = buttonObject.GetComponent<Image>();
            var colors = button.colors; colors.highlightedColor = new Color(.65f, 1, .85f); colors.pressedColor = new Color(1, .8f, .45f); button.colors = colors;
            var buttonLabel = Label(buttonObject.transform, font, "main 씬 버튼 클릭 확인", 32, 0, Color.white);
            buttonLabel.rectTransform.sizeDelta = rect.sizeDelta;
            var clicks = Label(canvasObject.transform, font, "main 씬 버튼 클릭: 0회", 28, -215, Color.white);
            Label(canvasObject.transform, font, "컨트롤러 트리거 또는 엄지와 검지 핀치로 선택하세요.\n녹색 포인터: 선택 가능 / 노란색 포인터: 누르는 중", 24, -330, new Color(.7f, .8f, .9f));
            var state = canvasObject.AddComponent<ValidationMainRig>();
            var serialized = new SerializedObject(state);
            serialized.FindProperty("status").objectReferenceValue = status;
            serialized.FindProperty("clicks").objectReferenceValue = clicks;
            serialized.FindProperty("testButton").objectReferenceValue = button;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }
    }

    private static Text Label(Transform parent, Font font, string value, int size, float y, Color color)
    {
        var root = new GameObject("Label", typeof(RectTransform), typeof(Text));
        root.transform.SetParent(parent, false);
        var text = root.GetComponent<Text>(); text.font = font; text.fontSize = size; text.text = value; text.color = color;
        text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow; text.verticalOverflow = VerticalWrapMode.Overflow;
        text.rectTransform.sizeDelta = new Vector2(1400, 90); text.rectTransform.anchoredPosition = new Vector2(0, y);
        return text;
    }
}
