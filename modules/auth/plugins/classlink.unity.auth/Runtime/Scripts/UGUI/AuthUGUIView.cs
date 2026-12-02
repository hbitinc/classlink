using System;
using UnityEngine;
using UnityEngine.UI;

namespace ClassLink.Unity.Auth.UGUI
{
    public enum AuthUIScreen
    {
        Entry, Complete, Checking, Success, InvalidCode, CapacityExceeded, NetworkError,
        OfflineNotice, OfflineExpired, SubscriptionExpired, Help, ExitConfirmation, ServiceUnavailable
    }

    [AddComponentMenu("")]
    public sealed class AuthUGUIView : MonoBehaviour, IAuthUI, IAuthContinueUI
    {
        public const int CodeLength = 6;
        [SerializeField] private GameObject entryStack;
        [SerializeField] private GameObject statusStack;
        [SerializeField] private Text[] digits;
        [SerializeField] private Button[] numberButtons;
        [SerializeField] private Button clearButton;
        [SerializeField] private Button deleteButton;
        [SerializeField] private Button submitButton;
        [SerializeField] private Button helpButton;
        [SerializeField] private Button exitButton;
        [SerializeField] private GameObject codeError;
        [SerializeField] private Text statusTitle;
        [SerializeField] private Text statusBody;
        [SerializeField] private Text statusDetail;
        [SerializeField] private Button statusButton;
        [SerializeField] private Text statusButtonLabel;
        private string code = string.Empty;
        private AuthState state;
        private AuthUIScreen screen;
        private bool initialized;
        public string Code => code;
        public AuthUIScreen Screen => screen;
        public bool CanSubmit => code.Length == CodeLength && state != AuthState.Authenticating && state != AuthState.Authenticated;
        public event Action<AuthRequest> Submitted;
        public event Action CancelRequested;
        public event Action ContinueRequested;

        private void Awake()
        {
            if (initialized) return;
            initialized = true;
            for (var i = 0; i < numberButtons.Length; i++)
            { var digit = i; numberButtons[i].onClick.AddListener(() => PressDigit(digit)); }
            clearButton.onClick.AddListener(ClearCode);
            deleteButton.onClick.AddListener(DeleteDigit);
            submitButton.onClick.AddListener(SubmitCode);
            helpButton.onClick.AddListener(() => ShowScreen(AuthUIScreen.Help));
            exitButton.onClick.AddListener(() => ShowScreen(AuthUIScreen.ExitConfirmation));
            statusButton.onClick.AddListener(ActivateStatusAction);
            ShowState(AuthState.Idle, null);
        }

        public void PressDigit(int digit)
        {
            if (digit < 0 || digit > 9 || code.Length >= CodeLength || state == AuthState.Authenticating || state == AuthState.Authenticated) return;
            code += digit.ToString();
            ShowScreen(code.Length == CodeLength ? AuthUIScreen.Complete : AuthUIScreen.Entry);
        }
        public void DeleteDigit()
        {
            if (state == AuthState.Authenticating || state == AuthState.Authenticated) return;
            if (code.Length > 0) code = code.Substring(0, code.Length - 1);
            ShowScreen(AuthUIScreen.Entry);
        }
        public void ClearCode()
        {
            if (state == AuthState.Authenticating || state == AuthState.Authenticated) return;
            code = string.Empty;
            ShowScreen(AuthUIScreen.Entry);
        }
        public void SubmitCode()
        {
            if (!CanSubmit) return;
            ShowState(AuthState.Authenticating, null);
            Submitted?.Invoke(new AuthRequest(code));
        }
        public void CancelAuthentication() => CancelRequested?.Invoke();

        public void ShowState(AuthState next, AuthResponse response)
        {
            state = next;
            if (next == AuthState.Authenticating) { ShowScreen(AuthUIScreen.Checking); return; }
            if (next == AuthState.Authenticated) { ShowScreen(AuthUIScreen.Success, "정상 인증"); return; }
            if (next == AuthState.Failed)
            {
                // Presentation adapter codes only; no HTTP endpoint/protocol or offline permission is implemented here.
                switch (response?.ErrorCode)
                {
                    case "invalid_code": ShowScreen(AuthUIScreen.InvalidCode); break;
                    case "capacity_exceeded": ShowScreen(AuthUIScreen.CapacityExceeded); break;
                    case "network_error": ShowScreen(AuthUIScreen.NetworkError); break;
                    case "offline_expired": ShowScreen(AuthUIScreen.OfflineExpired); break;
                    case "subscription_expired": ShowScreen(AuthUIScreen.SubscriptionExpired); break;
                    default: ShowScreen(AuthUIScreen.ServiceUnavailable); break;
                }
                return;
            }
            ShowScreen(code.Length == CodeLength ? AuthUIScreen.Complete : AuthUIScreen.Entry);
        }

        public void ShowScreen(AuthUIScreen next, string detail = null)
        {
            screen = next;
            var entry = next == AuthUIScreen.Entry || next == AuthUIScreen.Complete || next == AuthUIScreen.InvalidCode;
            entryStack.SetActive(entry);
            statusStack.SetActive(!entry);
            codeError.SetActive(next == AuthUIScreen.InvalidCode);
            for (var i = 0; i < digits.Length; i++) digits[i].text = i < code.Length ? code[i].ToString() : "·";
            submitButton.interactable = CanSubmit;
            // Keep the exact Figma disabled palette rather than multiplying the enabled blue.
            submitButton.targetGraphic.color = CanSubmit ? Hex("3478F6") : Hex("243754");
            if (entry) { Rebuild(entryStack); return; }

            var title = ""; var body = ""; var extra = ""; var label = "돌아가기"; var tone = Hex("3478F6");
            switch (next)
            {
                case AuthUIScreen.Checking: title = "인증 확인 중"; body = "서버에서 인증정보를 확인하고 있습니다."; label = "잠시만 기다려 주세요"; break;
                case AuthUIScreen.Success: title = "인증이 완료되었습니다!"; body = "이제 VR 콘텐츠를 이용하실 수 있습니다."; extra = detail ?? "정상 인증"; label = "콘텐츠 시작하기"; tone = Hex("59DCA5"); break;
                case AuthUIScreen.CapacityExceeded: title = "인증 수량 초과"; body = "구매한 기기 수량을 초과하였습니다."; extra = "학교 담당 선생님에게 문의해 주세요."; label = "확인"; tone = Hex("FF8585"); break;
                case AuthUIScreen.NetworkError: title = "네트워크 연결 오류"; body = "인터넷 연결 상태를 확인해 주세요."; label = "다시 연결"; tone = Hex("F2C16B"); break;
                case AuthUIScreen.OfflineNotice: title = "오프라인 사용 안내"; body = "인터넷에 연결되어 있지 않습니다."; extra = detail ?? "오프라인 사용 가능 여부를 확인해 주세요."; label = "콘텐츠 시작"; tone = Hex("F2C16B"); break;
                case AuthUIScreen.OfflineExpired: title = "인증 갱신 필요"; body = "오프라인 사용기간이 만료되었습니다."; extra = "인터넷에 연결해 주세요."; label = "다시 인증하기"; tone = Hex("FF8585"); break;
                case AuthUIScreen.SubscriptionExpired: title = "사용기간 만료"; body = "콘텐츠 사용기간이 종료되었습니다."; label = "새 인증코드 입력"; tone = Hex("F2C16B"); break;
                case AuthUIScreen.Help: title = "인증코드 안내"; body = "구매한 학교 담당 선생님에게 문의해 주세요."; extra = "클래스링크 콘텐츠몰에서 인증코드를 확인할 수 있습니다."; break;
                case AuthUIScreen.ExitConfirmation: title = "앱을 종료하시겠습니까?"; body = "인증되지 않은 콘텐츠는 사용할 수 없습니다."; label = "인증 화면으로 돌아가기"; tone = Color.white; break;
                default: title = "인증 서비스를 사용할 수 없습니다"; body = "인증 서비스 연결을 확인해 주세요."; extra = "관리자에게 문의해 주세요."; tone = Hex("FF8585"); break;
            }
            statusTitle.text = title;
            statusTitle.color = tone;
            statusTitle.GetComponent<LayoutElement>().preferredHeight = next == AuthUIScreen.CapacityExceeded ? 70 : 58;
            statusBody.text = body;
            statusDetail.text = extra;
            statusDetail.gameObject.SetActive(extra.Length > 0);
            statusButtonLabel.text = label;
            statusButton.interactable = next != AuthUIScreen.Checking;
            Rebuild(statusStack);
        }

        public void ActivateStatusAction()
        {
            if (screen == AuthUIScreen.Checking) return;
            if (screen == AuthUIScreen.Success || screen == AuthUIScreen.OfflineNotice)
            { ContinueRequested?.Invoke(); return; } // A screen can never grant authentication or load a scene.
            if (screen == AuthUIScreen.NetworkError && CanSubmit) { SubmitCode(); return; }
            if (screen == AuthUIScreen.SubscriptionExpired) code = string.Empty;
            ShowScreen(code.Length == CodeLength ? AuthUIScreen.Complete : AuthUIScreen.Entry);
        }

        private static void Rebuild(GameObject root)
        { LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)root.transform); }
        private static Color Hex(string value)
        { ColorUtility.TryParseHtmlString("#" + value, out var result); return result; }

#if UNITY_EDITOR
        public void Preview(AuthUIScreen preview)
        {
            code = preview == AuthUIScreen.Complete || preview == AuthUIScreen.InvalidCode ? "123456" : string.Empty;
            state = AuthState.Idle;
            ShowScreen(preview, preview == AuthUIScreen.Success ? "VR 안전교육 체험  ·  테스트 학교  ·  정상 인증" : preview == AuthUIScreen.OfflineNotice ? "남은 오프라인 사용기간: 2일" : null);
        }
#endif
    }
}
