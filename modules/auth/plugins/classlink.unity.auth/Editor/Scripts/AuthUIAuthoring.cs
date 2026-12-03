using System;
using System.IO;
using System.Linq;
using ClassLink.Unity.Auth.UGUI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ClassLink.Unity.Auth.Editor
{
    // SDK authoring automation only. Deliberately has no MenuItem or consumer configuration UI.
    public static class AuthUIAuthoring
    {
        public const string Root = "Packages/classlink.unity.auth/Runtime/Data";
        public const string PrefabPath = Root + "/Prefabs/AuthUI.prefab";
        private const string ActionsPath = Root + "/Input/AuthUI.inputactions";
        private static Font regular;
        private static Font bold;
        private static Sprite logo;
        private static readonly Color White = Color.white;
        private static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out var color); return color; }

        public static void Build()
        {
            AssetDatabase.Refresh();
            var importer = (TextureImporter)AssetImporter.GetAtPath(Root + "/Images/ClassLinkMark.png");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            regular = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Fonts/NotoSansKR-Regular.otf");
            bold = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Fonts/NotoSansKR-Bold.otf");
            logo = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Images/ClassLinkMark.png");
            if (regular == null || bold == null || logo == null) throw new InvalidOperationException("Auth UI source resources are missing.");
            EnsureInputActions();

            var canvasRoot = new GameObject("ClassLink Auth Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(TrackedDeviceRaycaster), typeof(AuthVRCanvasPlacement));
            canvasRoot.SetActive(false);
            var canvas = canvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.vertexColorAlwaysGammaSpace = true;
            var trackedRaycaster = canvasRoot.GetComponent<TrackedDeviceRaycaster>();
            trackedRaycaster.maxDistance = 8;
            trackedRaycaster.checkFor3DOcclusion = trackedRaycaster.checkFor2DOcclusion = false;
            var rect = (RectTransform)canvasRoot.transform;
            rect.sizeDelta = new Vector2(1920, 1080);
            rect.position = new Vector3(0, 0, 3);
            rect.localScale = Vector3.one * .0025f;
            var scaler = canvasRoot.GetComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 1;
            var view = canvasRoot.AddComponent<AuthUGUIView>();
            var background = Box("Background", canvasRoot.transform, 1920, 1080, Hex("0B1222"), 0);
            background.raycastTarget = false;
            var entry = Stack("Entry", canvasRoot.transform);
            Header(entry);
            Label("Title", entry, "콘텐츠 사용 인증", 48, 58, White, true);
            Label("Instruction", entry, "구매 시 발급받은 인증코드 6자리를 입력해 주세요.", 26, 38, White);
            var code = Row("Code input", entry, 454, 76, 14);
            var digits = new Text[6];
            for (var i = 0; i < 6; i++)
            {
                var slot = Box("Digit " + i, code, 64, 76, Hex("131E31"), 14);
                digits[i] = FillLabel(slot.transform, "·", 36, White);
            }
            var error = Box("Authentication error", entry, 900, 34, Color.black, 0);
            var errorLabel = FillLabel(error.transform, "", 23, Hex("FF8585"));
            errorLabel.supportRichText = false; errorLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            errorLabel.resizeTextForBestFit = true; errorLabel.resizeTextMinSize = 14; errorLabel.resizeTextMaxSize = 23;
            error.gameObject.SetActive(false);
            var keypad = Node("Numeric keypad", entry, 478, 316);
            Vertical(keypad, 12);
            var numbers = new Button[10]; Button clear = null, delete = null;
            for (var row = 0; row < 4; row++)
            {
                var line = Row("Keypad row " + row, keypad, 478, 70, 14);
                for (var col = 0; col < 3; col++)
                {
                    var number = row * 3 + col + 1;
                    var label = row < 3 ? number.ToString() : col == 0 ? "초기화" : col == 1 ? "0" : "삭제";
                    var button = Button(label, line, 150, 70, Hex("1B2A42"), 32);
                    if (row < 3) numbers[number] = button;
                    else if (col == 0) clear = button;
                    else if (col == 1) numbers[0] = button;
                    else delete = button;
                }
            }
            var submit = Button("인증하기", entry, 560, 76, Hex("243754"), 28);
            var links = Row("Exit", entry, 110, 26, 0);
            var exit = ExitButton(links);
            Footer(entry);

            var status = Stack("Status", canvasRoot.transform);
            Header(status);
            var panel = Box("Status panel", status, 1040, -1, Hex("101B30"), 32);
            var vertical = Vertical((RectTransform)panel.transform, 40);
            vertical.padding = new RectOffset(60, 60, 70, 70);
            var title = Label("Title", panel.transform, "인증 확인 중", 48, 58, Hex("3478F6"), true, 920);
            var body = Label("Body", panel.transform, "서버에서 인증정보를 확인하고 있습니다.", 28, 34, White, false, 920);
            var detail = Label("Detail", panel.transform, "", 26, 31, Hex("A9B9D1"), false, 920);
            var action = Button("잠시만 기다려 주세요", panel.transform, 560, 76, Hex("3478F6"), 28);
            Footer(status);
            var serialized = new SerializedObject(view);
            Set(serialized, "entryStack", entry.gameObject); Set(serialized, "statusStack", status.gameObject);
            SetArray(serialized, "digits", digits); SetArray(serialized, "numberButtons", numbers);
            Set(serialized, "clearButton", clear); Set(serialized, "deleteButton", delete); Set(serialized, "submitButton", submit);
            Set(serialized, "exitButton", exit); Set(serialized, "codeError", error.gameObject);
            Set(serialized, "codeErrorLabel", errorLabel);
            Set(serialized, "statusTitle", title); Set(serialized, "statusBody", body); Set(serialized, "statusDetail", detail);
            Set(serialized, "statusButton", action); Set(serialized, "statusButtonLabel", action.GetComponentInChildren<Text>());
            serialized.ApplyModifiedPropertiesWithoutUndo();
            canvasRoot.SetActive(true);
            view.Preview(AuthScreen.Entry);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            Canvas.ForceUpdateCanvases();
            view.Present(new AuthPresentation(AuthState.Initializing, AuthScreen.Hidden));
            PrefabUtility.SaveAsPrefabAsset(canvasRoot, PrefabPath);
            UnityEngine.Object.DestroyImmediate(canvasRoot);

            var previous = SceneManager.GetActiveScene();
            var existing = SceneManager.GetSceneByPath(AuthSetup.AuthScenePath);
            var opened = !existing.isLoaded;
            var scene = opened ? EditorSceneManager.OpenScene(AuthSetup.AuthScenePath, OpenSceneMode.Additive) : existing;
            try
            {
                foreach (var root in scene.GetRootGameObjects())
                    if (root.GetComponent<AuthSceneController>() == null) UnityEngine.Object.DestroyImmediate(root);
                var camera = CreateCamera(scene);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
                instance.GetComponent<Canvas>().worldCamera = camera;
                CreateXRInputRig(scene, null, "Auth Input Rig");
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
            Debug.Log("ClassLink: Figma UI authored as a world-space UGUI prefab and installed in AuthScene.");
        }

        public static Camera CreateCamera(Scene scene)
        {
            var root = new GameObject("Auth VR Camera", typeof(Camera), typeof(AudioListener));
            root.tag = "MainCamera";
            SceneManager.MoveGameObjectToScene(root, scene);
            var camera = root.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Hex("0B1222");
            camera.fieldOfView = 2 * Mathf.Atan(1080 * .0025f / 6) * Mathf.Rad2Deg;
            camera.nearClipPlane = .05f; camera.farClipPlane = 20;
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null)
                camera.stereoTargetEye = StereoTargetEyeMask.Both;
            if (EditorSceneManager.IsPreviewScene(scene)) camera.scene = scene;
            var pose = root.AddComponent<TrackedPoseDriver>();
            // Inline actions are enabled/disabled by TrackedPoseDriver itself. Asset references would need a separate owner.
            pose.ignoreTrackingState = false;
            pose.positionInput = HeadAction("Position", "centerEyePosition", "Vector3");
            pose.rotationInput = HeadAction("Rotation", "centerEyeRotation", "Quaternion");
            pose.trackingStateInput = HeadAction("Tracking State", "trackingState", "Integer");
            return camera;
        }

        private static InputActionProperty HeadAction(string name, string control, string type) =>
            new InputActionProperty(new InputAction(name, InputActionType.Value, "<XRHMD>/" + control, expectedControlType: type));

        public static void CaptureAllScreens()
        {
            Directory.CreateDirectory("Logs/AuthUI");
            var scene = EditorSceneManager.NewPreviewScene();
            var texture = new RenderTexture(1920, 1080, 24);
            var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
                var camera = CreateCamera(scene);
                camera.aspect = 16f / 9;
                camera.targetTexture = texture;
                instance.GetComponent<Canvas>().worldCamera = camera;
                var view = instance.GetComponent<AuthUGUIView>();
                var index = 0;
                void Capture(string name)
                {
                    foreach (var label in instance.GetComponentsInChildren<Text>(true))
                        label.font.RequestCharactersInTexture(label.text,label.fontSize,label.fontStyle);
                    Canvas.ForceUpdateCanvases();
                    LayoutRebuilder.ForceRebuildLayoutImmediate(instance.GetComponent<RectTransform>());
                    camera.Render(); Canvas.ForceUpdateCanvases(); camera.Render();
                    RenderTexture.active = texture;
                    pixels.ReadPixels(new Rect(0,0,1920,1080),0,0); pixels.Apply();
                    var stem = "Logs/AuthUI/" + (++index).ToString("00") + "-" + name;
                    File.WriteAllBytes(stem + ".png",pixels.EncodeToPNG());
                    File.WriteAllLines(stem + "-geometry.txt",instance.GetComponentsInChildren<RectTransform>(false).Select(item => item.name + " " + item.rect + " position=" + item.position));
                }
                foreach (var screen in Enum.GetValues(typeof(AuthScreen)).Cast<AuthScreen>())
                { view.Preview(screen); Capture(screen.ToString()); }
                view.Preview(AuthScreen.Entry);
                for (var i = 0; i < 6; i++) view.PressDigit(i + 1);
                Capture("EntryComplete");
                view.Present(new AuthPresentation(AuthState.Failed,AuthScreen.Entry,errorMessage:"유효하지 않은 인증코드입니다. 다시 확인해 주세요."));
                Capture("EntryError");
                view.Present(new AuthPresentation(AuthState.Failed,AuthScreen.SubscriptionExpired,AuthAction.ConfirmExit)); Capture("SubscriptionExit");
                view.Present(new AuthPresentation(AuthState.Failed,AuthScreen.OfflineExpired,AuthAction.ConfirmExit)); Capture("RenewalExit");
            }
            finally
            {
                RenderTexture.active = previous;
                foreach (var root in scene.GetRootGameObjects())
                    if (root.TryGetComponent<Camera>(out var camera)) camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(pixels);
                UnityEngine.Object.DestroyImmediate(texture);
                EditorSceneManager.ClosePreviewScene(scene);
            }
            Debug.Log("ClassLink: UGUI state renders saved under Logs/AuthUI.");
        }

        private static void EnsureInputActions()
        {
            if (AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath) != null) return;
            using (var defaults = new DefaultInputActions())
            {
                var actions = defaults.asset;
                actions.FindAction("UI/TrackedDevicePosition", true).wantsInitialStateCheck = true;
                actions.FindAction("UI/TrackedDeviceOrientation", true).wantsInitialStateCheck = true;
                var player = actions.FindActionMap("Player", false);
                if (player != null) actions.RemoveActionMap(player);
                var diskRoot = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(AuthSetup.AuthScenePath).resolvedPath;
                File.WriteAllText(Path.Combine(diskRoot, "Runtime/Data/Input/AuthUI.inputactions"), actions.ToJson());
            }
            AssetDatabase.ImportAsset(ActionsPath, ImportAssetOptions.ForceSynchronousImport);
        }
        private static InputActionReference Reference(string path) => AssetDatabase.LoadAllAssetsAtPath(ActionsPath)
            .OfType<InputActionReference>().First(reference => reference.action.actionMap.name + "/" + reference.action.name == path);
        private static void BindUIActions(InputSystemUIInputModule module)
        {
            module.pointerBehavior = UIPointerBehavior.AllPointersAsIs;
            module.actionsAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
            module.point = Reference("UI/Point"); module.leftClick = Reference("UI/Click");
            module.rightClick = Reference("UI/RightClick"); module.middleClick = Reference("UI/MiddleClick");
            module.scrollWheel = Reference("UI/ScrollWheel"); module.move = Reference("UI/Navigate");
            module.submit = Reference("UI/Submit"); module.cancel = Reference("UI/Cancel");
            module.trackedDevicePosition = Reference("UI/TrackedDevicePosition"); module.trackedDeviceOrientation = Reference("UI/TrackedDeviceOrientation");
        }

        public static GameObject CreateXRInputRig(Scene scene, Transform origin, string name)
        {
            const string materialPath = Root + "/Materials/XRPointer.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Graphic.defaultGraphicMaterial) { name = "XR Pointer" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            var root = new GameObject(name);
            root.SetActive(false);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.AddComponent<EventSystem>();
            var module = root.AddComponent<InputSystemUIInputModule>();
            BindUIActions(module);
            module.xrTrackingOrigin = origin;
            var rig = root.AddComponent<AuthXRPointerRig>();
            var serialized = new SerializedObject(rig);
            var hands = serialized.FindProperty("hands");
            hands.arraySize = 2;
            for (var i = 0; i < 2; i++)
            {
                var hand = hands.GetArrayElementAtIndex(i);
                hand.FindPropertyRelative("left").boolValue = i == 0;
                var controller = new GameObject(i == 0 ? "Left Controller" : "Right Controller");
                controller.transform.SetParent(root.transform, false);
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Controller proxy";
                body.transform.SetParent(controller.transform, false);
                body.transform.localScale = new Vector3(.035f, .065f, .035f);
                body.transform.localPosition = new Vector3(0, -.025f, 0);
                UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
                body.GetComponent<Renderer>().sharedMaterial = material;
                var rayObject = new GameObject(controller.name + " Ray", typeof(LineRenderer));
                rayObject.transform.SetParent(root.transform, false);
                var ray = rayObject.GetComponent<LineRenderer>();
                ray.sharedMaterial = material; ray.positionCount = 2; ray.useWorldSpace = true;
                ray.startWidth = .0035f; ray.endWidth = .002f; ray.numCapVertices = 4;
                ray.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; ray.receiveShadows = false;
                ray.enabled = false;
                var cursor = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                cursor.name = controller.name + " Cursor";
                cursor.transform.SetParent(root.transform, false);
                cursor.transform.localScale = Vector3.one * .018f;
                UnityEngine.Object.DestroyImmediate(cursor.GetComponent<Collider>());
                cursor.GetComponent<Renderer>().sharedMaterial = material;
                cursor.SetActive(false); controller.SetActive(false);
                hand.FindPropertyRelative("controller").objectReferenceValue = controller.transform;
                hand.FindPropertyRelative("body").objectReferenceValue = body.GetComponent<Renderer>();
                hand.FindPropertyRelative("ray").objectReferenceValue = ray;
                hand.FindPropertyRelative("cursor").objectReferenceValue = cursor.transform;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            root.SetActive(true);
            return root;
        }

        private static RectTransform Node(string name, Transform parent, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(LayoutElement)).transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(width, Mathf.Max(height, 0));
            var layout = rect.GetComponent<LayoutElement>(); layout.preferredWidth = width; layout.preferredHeight = height;
            return rect;
        }
        private static RectTransform Stack(string name, Transform parent)
        {
            var rect = Node(name, parent, 1040, -1);
            Vertical(rect, 24);
            rect.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rect;
        }
        private static VerticalLayoutGroup Vertical(RectTransform rect, float spacing)
        {
            var group = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            group.spacing = spacing; group.childAlignment = TextAnchor.MiddleCenter;
            group.childControlHeight = true; group.childControlWidth = true;
            group.childForceExpandHeight = false; group.childForceExpandWidth = false;
            return group;
        }
        private static RectTransform Row(string name, Transform parent, float width, float height, float spacing)
        {
            var rect = Node(name, parent, width, height);
            var group = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.spacing = spacing; group.childAlignment = TextAnchor.MiddleCenter;
            group.childControlHeight = true; group.childControlWidth = true;
            group.childForceExpandHeight = false; group.childForceExpandWidth = false;
            return rect;
        }
        private static AuthRoundedGraphic Box(string name, Transform parent, float width, float height, Color color, float radius)
        {
            var rect = Node(name, parent, width, height);
            var graphic = rect.gameObject.AddComponent<AuthRoundedGraphic>();
            graphic.color = color; graphic.Radius = radius; graphic.raycastTarget = false;
            return graphic;
        }
        private static Text Label(string name, Transform parent, string text, int size, float height, Color color, bool heavy = false, float width = 1040)
        {
            var rect = Node(name, parent, width, height);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = heavy ? bold : regular; label.fontSize = size; label.text = text; label.color = color;
            label.alignment = TextAnchor.MiddleCenter; label.supportRichText = false; label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow; label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }
        private static Text FillLabel(Transform parent, string text, int size, Color color)
        {
            var label = Label("Label", parent, text, size, 0, color);
            var rect = label.rectTransform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
            return label;
        }
        private static Button Button(string text, Transform parent, float width, float height, Color color, int size)
        {
            var box = Box(text, parent, width, height, color, 14);
            box.raycastTarget = true;
            var button = box.gameObject.AddComponent<Button>(); button.targetGraphic = box;
            var colors = button.colors; colors.normalColor = White; colors.highlightedColor = White;
            colors.selectedColor = White; colors.disabledColor = White;
            colors.highlightedColor = new Color(.65f, 1, .85f, 1); colors.pressedColor = new Color(1, .8f, .45f, 1);
            button.colors = colors;
            FillLabel(box.transform, text, size, White);
            return button;
        }
        private static Button ExitButton(Transform parent)
        {
            var row = Row("앱 종료", parent, 110, 26, 8);
            var hitArea = row.gameObject.AddComponent<AuthRoundedGraphic>();
            hitArea.color = Color.clear; hitArea.raycastTarget = true;
            var icon = Node("Power icon", row, 24, 24).gameObject.AddComponent<AuthPowerGraphic>();
            icon.color = Hex("A9B9D1"); icon.raycastTarget = false;
            var label = Label("Label", row, "앱 종료", 22, 26, Hex("A9B9D1"), false, 78);
            var button = row.gameObject.AddComponent<Button>(); button.targetGraphic = label;
            return button;
        }
        private static void Header(Transform parent)
        {
            var header = Row("Header", parent, 344, 72, 24);
            var mark = Node("ClassLink mark", header, 72, 72).gameObject.AddComponent<Image>();
            mark.sprite = logo; mark.preserveAspect = true; mark.raycastTarget = false;
            var brand = Node("Brand", header, 150, 59);
            var group = Vertical(brand, 2); group.childAlignment = TextAnchor.MiddleLeft;
            Label("ClassLink", brand, "ClassLink", 32, 38, White, true, 150).alignment = TextAnchor.MiddleLeft;
            Label("License service", brand, "LICENSE SERVICE", 16, 19, Hex("A9B9D1"), false, 150).alignment = TextAnchor.MiddleLeft;
            Label("SDK version", header, "SDK v1.1.1", 18, 22, Hex("A9B9D1"), false, 74);
        }
        private static void Footer(Transform parent) => Label("Powered by", parent, "Powered by ClassLink · HBIT Inc.", 18, 22, Hex("7C90AE"));
        private static void Set(SerializedObject target, string name, UnityEngine.Object value) => target.FindProperty(name).objectReferenceValue = value;
        private static void SetArray(SerializedObject target, string name, UnityEngine.Object[] values)
        {
            var property = target.FindProperty(name); property.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
