using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ClassLink.Unity.Auth.UGUI
{
    [AddComponentMenu("")]
    public sealed class AuthUGUIView : MonoBehaviour, IAuthUI
    {
        public const int CodeLength = 6;
        [SerializeField] private GameObject entryStack;
        [SerializeField] private GameObject statusStack;
        [SerializeField] private Text[] digits;
        [SerializeField] private Button[] numberButtons;
        [SerializeField] private Button clearButton;
        [SerializeField] private Button deleteButton;
        [SerializeField] private Button submitButton;
        [SerializeField] private Button exitButton;
        [SerializeField] private GameObject codeError;
        [SerializeField] private Text codeErrorLabel;
        [SerializeField] private Text statusTitle;
        [SerializeField] private Text statusBody;
        [SerializeField] private Text statusDetail;
        [SerializeField] private Button statusButton;
        [SerializeField] private Text statusButtonLabel;
        private string code = string.Empty;
        private AuthState state;
        private AuthScreen screen = AuthScreen.Hidden;
        private Coroutine errorRoutine;
        public string Code => code;
        public AuthScreen Screen => screen;
        public bool CanSubmit => screen == AuthScreen.Entry && code.Length == CodeLength && state != AuthState.Authenticating;
        public event Action<string> Submitted;
        public event Action PrimaryRequested;
        public event Action ExitRequested;

        private void Awake()
        {
            for (var i = 0; i < numberButtons.Length; i++)
            { var digit = i; numberButtons[i].onClick.AddListener(() => PressDigit(digit)); }
            clearButton.onClick.AddListener(ClearCode);
            deleteButton.onClick.AddListener(DeleteDigit);
            submitButton.onClick.AddListener(SubmitCode);
            exitButton.onClick.AddListener(() => ExitRequested?.Invoke());
            statusButton.onClick.AddListener(ActivateStatusAction);
            Present(new AuthPresentation(AuthState.Initializing, AuthScreen.Hidden));
        }

        public void PressDigit(int digit)
        {
            if (screen != AuthScreen.Entry || state == AuthState.Authenticating || digit < 0 || digit > 9 || code.Length >= CodeLength) return;
            code += digit.ToString(); RenderEntry();
        }
        public void DeleteDigit()
        {
            if (screen != AuthScreen.Entry || state == AuthState.Authenticating) return;
            if (code.Length > 0) code = code.Substring(0, code.Length - 1);
            RenderEntry();
        }
        public void ClearCode()
        {
            if (screen != AuthScreen.Entry || state == AuthState.Authenticating) return;
            code = string.Empty; RenderEntry();
        }
        public void SubmitCode()
        {
            if (!CanSubmit) return;
            Submitted?.Invoke(code);
        }
        public void ActivateStatusAction() { if (statusButton.interactable) PrimaryRequested?.Invoke(); }

        public void Present(AuthPresentation presentation)
        {
            if (presentation == null) return;
            HideError();
            state = presentation.State; screen = presentation.Screen;
            if (presentation.ResetCode) code = string.Empty;
            var visible = screen != AuthScreen.Hidden;
            GetComponent<Canvas>().enabled = visible;
            foreach (var raycaster in GetComponents<BaseRaycaster>()) raycaster.enabled = visible;
            entryStack.SetActive(screen == AuthScreen.Entry);
            statusStack.SetActive(visible && screen != AuthScreen.Entry);
            if (!visible) return;
            if (screen == AuthScreen.Entry)
            {
                RenderEntry();
                if (!string.IsNullOrWhiteSpace(presentation.ErrorMessage))
                {
                    codeErrorLabel.text = OneLine(presentation.ErrorMessage);
                    codeError.SetActive(true);
                    Rebuild(entryStack);
                    if (Application.isPlaying) errorRoutine = StartCoroutine(ClearErrorAfterDelay());
                }
                return;
            }
            var title = ""; var body = ""; var extra = ""; var label = ""; var tone = Hex("3478F6");
            switch (screen)
            {
                case AuthScreen.Checking: title = "인증 확인 중"; body = "서버에서 인증정보를 확인하고 있습니다."; label = "잠시만 기다려 주세요"; break;
                case AuthScreen.Success: title = "인증이 완료되었습니다!"; body = "이제 VR 콘텐츠를 이용하실 수 있습니다."; label = "콘텐츠 시작하기"; tone = Hex("59DCA5"); break;
                case AuthScreen.OfflineNotice: title = "오프라인 사용 안내"; body = "인터넷에 연결되어 있지 않습니다."; extra = "남은 오프라인 사용기간: " + presentation.RemainingOfflineDays + "일"; label = "콘텐츠 시작"; tone = Hex("F2C16B"); break;
                case AuthScreen.OfflineExpired: title = "인증 갱신 필요"; body = "오프라인 사용기간이 만료되었습니다."; extra = "인터넷에 연결해 주세요."; label = presentation.PrimaryAction == AuthAction.ConfirmExit ? "종료하기" : "다시 인증하기"; tone = Hex("FF8585"); break;
                case AuthScreen.SubscriptionExpired: title = "사용기간 만료"; body = "콘텐츠 사용기간이 종료되었습니다."; label = presentation.PrimaryAction == AuthAction.ConfirmExit ? "종료하기" : "새 인증코드 입력"; tone = Hex("F2C16B"); break;
                case AuthScreen.Help: title = "인증코드 안내"; body = "클래스링크에 문의해주시기 바랍니다."; extra = "Mail. class_link@naver.com / Tel. 010-8076-4199"; label = "종료하기"; break;
                case AuthScreen.ExitConfirmation: title = "앱을 종료하시겠습니까?"; body = "인증되지 않은 콘텐츠는 사용할 수 없습니다."; label = "확인"; tone = Color.white; break;
            }
            statusTitle.text = title; statusTitle.color = tone;
            statusBody.text = body;
            statusDetail.text = extra; statusDetail.gameObject.SetActive(extra.Length > 0);
            statusButtonLabel.text = label;
            statusButton.interactable = presentation.PrimaryAction != AuthAction.None;
            Rebuild(statusStack);
        }

        private void RenderEntry()
        {
            for (var i = 0; i < digits.Length; i++) digits[i].text = i < code.Length ? code[i].ToString() : "·";
            var editable = state != AuthState.Authenticating;
            foreach (var button in numberButtons) button.interactable = editable;
            clearButton.interactable = deleteButton.interactable = editable;
            submitButton.interactable = CanSubmit;
            submitButton.targetGraphic.color = CanSubmit ? Hex("3478F6") : Hex("243754");
            Rebuild(entryStack);
        }
        private IEnumerator ClearErrorAfterDelay()
        {
            yield return new WaitForSecondsRealtime(2);
            errorRoutine = null;
            codeError.SetActive(false);
            if (screen == AuthScreen.Entry) Rebuild(entryStack);
        }
        private void HideError()
        {
            if (errorRoutine != null) StopCoroutine(errorRoutine);
            errorRoutine = null; codeError.SetActive(false);
        }
        private void OnDisable() { if (codeError != null) HideError(); }
        private static string OneLine(string value)
        {
            value = value.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
            return value.Length <= 64 ? value : value.Substring(0, 63) + "…";
        }
        private static void Rebuild(GameObject root) => LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)root.transform);
        private static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out var result); return result; }

#if UNITY_EDITOR
        public void Preview(AuthScreen preview)
        {
            code = string.Empty;
            var action = preview == AuthScreen.Success || preview == AuthScreen.OfflineNotice ? AuthAction.Continue
                : preview == AuthScreen.ExitConfirmation ? AuthAction.Quit
                : preview == AuthScreen.Help ? AuthAction.ConfirmExit
                : preview == AuthScreen.SubscriptionExpired || preview == AuthScreen.OfflineExpired ? AuthAction.EnterCode : AuthAction.None;
            Present(new AuthPresentation(AuthState.Idle, preview, action, remainingOfflineDays: 2));
        }
#endif
    }
}
