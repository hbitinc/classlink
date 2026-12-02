using ClassLink.Unity.Auth.UGUI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR;

namespace ClassLink.Unity.Auth.Validation
{
    public sealed class ValidationMainRig : MonoBehaviour
    {
        [SerializeField] private Text status;
        [SerializeField] private Text clicks;
        [SerializeField] private Button testButton;
        public int ClickCount { get; private set; }
        private float nextUpdate;

        private void Awake() => testButton.onClick.AddListener(CountClick);
        private void CountClick() { ClickCount++; clicks.text = "main 씬 버튼 클릭: " + ClickCount + "회"; }
        private void Update()
        {
            if (Time.unscaledTime < nextUpdate) return;
            nextUpdate = Time.unscaledTime + .5f;
            var cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None).Length;
            var listeners = FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length;
            var systems = FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length;
            var pointers = FindObjectsByType<AuthXRPointerRig>(FindObjectsSortMode.None).Length;
            var auth = FindObjectsByType<AuthSceneController>(FindObjectsSortMode.None).Length;
            var state = AuthStateManager.Instance;
            status.text = "현재 씬: main (빌드 인덱스 1)\n"
                + "인증 상태: " + (state != null ? state.State.ToString() : "없음") + "   XR: " + (XRSettings.isDeviceActive ? "사용 중" : "Editor 미리보기")
                + "\nCamera " + cameras + " / AudioListener " + listeners + " / EventSystem " + systems + " / PointerRig " + pointers
                + "\n남아 있는 AuthSceneController: " + auth;
        }
    }
}
