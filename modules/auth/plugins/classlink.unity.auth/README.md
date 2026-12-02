# ClassLink Unity Auth

Unity **6.3 (6000.3)**용 UPM 패키지 `classlink.unity.auth`, 초기 버전 0.1.0.
Quest 앱의 `AuthScene → 인증 → 개발사 시작 씬` 흐름을 제공합니다.
실제 서버 통신, 인증 UI 디자인, 인증 방식, 서버 주소, XR 입력은 정의하지 않습니다.
기본 백엔드는 항상 `backend_not_configured` 실패를 반환합니다. 성공 시뮬레이터는 포함하지 않습니다.

## 설치

Unity Package Manager에서 **Install package from disk**로 이 폴더의 `package.json`을 선택합니다.
또는 프로젝트 `Packages/manifest.json`에 로컬 패키지 경로를 추가합니다.

```json
"classlink.unity.auth": "file:E:/Development/Company/WITHUGAMES/Projects/classlink/modules/auth/plugins/classlink.unity.auth"
```

다른 개발 환경에서는 해당 경로를 변경하세요. 파일과 폴더의 `.meta`를 함께 유지해야 합니다.
Runtime과 Editor는 별도 asmdef이며 플레이어에 UnityEditor 참조가 들어가지 않습니다.
사용자 asmdef에서 SDK 타입을 사용하려면 `ClassLink.Unity.Auth`를 참조하세요.

## 자동 초기 설정

패키지 설치 후 별도의 설정 화면이나 ClassLink 메뉴를 사용하지 않습니다.
Editor가 최초 설치 시 **활성 Build Profile의 기존 씬 목록에서 첫 번째 활성 콘텐츠 씬**을 개발사 시작 씬으로 기록합니다.
활성 custom Profile이 없으면 전역 씬 목록을 사용합니다. 이 씬은 Assets 아래에 저장된 씬이어야 합니다.
그 뒤 AuthScene을 활성 상태로 0번에 등록하고 Play 시작 씬도 지정합니다.
이미 기록된 개발사 시작 씬과 SDK의 백엔드 연결은 보존하며, 씬 순서를 바꿔도 자동으로 다른 시작 씬을 선택하지 않습니다.

기존 활성 콘텐츠 씬이 없거나 에셋을 찾을 수 없으면 임의로 씬을 선택하지 않고 초기화를 기다립니다.
일반 Unity Build Profiles에 정상적인 앱 시작 씬이 등록되면 Editor 이벤트/점검에서 초기화를 다시 시도합니다.
초기화가 끝나지 않았거나 필수 씬이 누락되면 인증과 빌드를 실패 처리합니다.

**SDK 설치 시 기존 씬 인덱스가 변경됩니다.** AuthScene이 0번에 삽입되므로 기존 `LoadScene(0)` 등의 하드코딩을 확인하고 씬 경로/GUID를 사용하세요.
이 변경은 최초 자동 적용 로그에도 표시합니다.
자동 생성 설정은 `Assets/ClassLink/Resources/ClassLink/AuthSettings.asset`에 저장하며 `.meta`와 함께 커밋합니다.
설정 필드는 일반 Inspector에 노출하지 않습니다. SDK 패키지 안에는 프로젝트별 설정을 쓰지 않습니다.
인증 정보나 비밀 키를 설정 에셋에 저장하지 마세요.

초기화 후 전역 목록 및 Assets 아래 모든 Build Profile의 override 씬 목록에서 AuthScene의 이동·목록 삭제·비활성화·중복을 자동 복원합니다.
전역 변경 이벤트와 1초 주기 Profile 점검, 재진입 가드와 동일성 비교를 사용합니다.
다른 콘텐츠 씬의 순서·활성 상태는 유지하므로 별도 Profile에 기록된 개발사 씬이 없으면 빌드 검증에서 차단합니다.
패키지 AuthScene 또는 `.meta` 자체가 삭제되면 패키지 복구가 필요합니다.

개발사 씬은 GUID로 경로 이동을 추적합니다. Play 중/빌드 중에는 목록을 수정하지 않습니다.
SDK 제거 시 생성된 설정과 빌드 목록의 AuthScene을 제거하고 `EditorSceneManager.playModeStartScene`도 재설정하세요.

## Runtime 동작

- 패키지 `Runtime/Scenes/AuthScene.unity`의 `AuthSceneController`가 시작합니다.
- 전용 빈 루트에 `AuthStateManager`를 만들고 그 객체만 `DontDestroyOnLoad`로 유지합니다.
- AuthScene에 배치된 `IAuthUI` 구현 MonoBehaviour의 `Submitted`/`CancelRequested`를 연결합니다.
  같은 씬의 모든 루트와 자식을 확인하며 UI가 둘 이상이면 인증을 중단합니다.
  다른 씬이나 영속 객체의 UI는 연결하지 않으며, UI를 동적으로 생성하지 않습니다.
  이벤트 구독은 Start에서 이뤄지므로 UI는 `Awake`/`OnEnable`에서 제출하지 말고 사용자 입력 또는 이후 프레임에 제출하세요.
- UI가 없으면 빈 `AuthRequest`로 한 번 시도합니다. 미지정 백엔드는 실패하고 AuthScene에 남습니다.
- 실패·예외·null 응답·취소 시 개발사 씬을 로드하지 않습니다. UI에서 실패 후 재제출할 수 있습니다.
- 동시 제출을 차단하고 취소된 이전 요청의 늦은 성공 응답을 무시합니다.
  취소는 결과 무효화이며, 네트워크 중단은 백엔드의 CancellationToken 지원에 달려 있습니다.
- 성공하면 설정한 전체 씬 경로가 빌드에 있는지 확인한 뒤 `LoadSceneMode.Single`로 로드합니다.
  AuthScene 컨트롤러와 UI는 씬과 함께 제거되고 인증 상태만 유지됩니다.
  완료된 요청의 백엔드 참조를 상태 관리자 필드에 보관하지 않습니다.

AuthScene은 컨트롤러만 포함합니다. 카메라·Canvas·XR 리그·입력 시스템·리소스 디자인은 제공하지 않으므로
기본 상태에서는 화면이 비어 있을 수 있습니다. SDK 담당자가 필요한 인증 UI와 XR 리그를 AuthScene에 배치합니다.
UI를 이루는 프리팹 인스턴스를 씬 안에 배치할 수 있지만, 별도 UI 프리팹 설정/동적 생성 경로는 제공하지 않습니다.
UI/백엔드 구현에서 직접 영속화를 추가하면 그 객체의 수명은 구현자의 책임입니다.
기존 콘텐츠 GameObject를 탐색하거나 비활성화·수정하지 않습니다.

`AuthStateManager.Instance.State`, `.Response`, `.Changed`로 결과를 읽을 수 있습니다.
SDK가 생성한 영속 객체는 관리자 하나이며, 응답에는 subject ID와 오류 코드만 저장합니다.
로그아웃·토큰 갱신·세션 복원·시간 제한·네트워크 재시도 정책은 아직 구현하지 않았습니다.

## 백엔드와 UI 확장

일반 사용자에게 백엔드/UI를 선택하게 하지 않습니다. 아래는 SDK 통합 담당자용 연결부입니다.
SDK 담당자가 `Assets`에 `AuthBackendProvider` 파생 ScriptableObject를 준비하고
Editor 통합 코드에서 `AuthSetup.Apply(SceneAsset, AuthBackendProvider)`로 백엔드를 연결합니다.
인증 UI는 AuthScene에 직접 배치하고 `IAuthUI`를 구현합니다. 사용자에게 UI 에셋 선택을 요구하지 않습니다.
이 API는 사용자 메뉴/설정 화면을 등록하지 않으며, 자동 초기화는 기존 연결을 덮어쓰지 않습니다.
서버와 UI가 아직 구현되지 않은 기본 배포본은 빈 백엔드 연결로 인증에 실패합니다.
AuthSettings에는 시작 씬 경로/GUID와 백엔드만 저장합니다. 별도의 초기화 완료 bool은 없으며,
기록된 GUID/경로의 유무와 실제 씬 에셋으로 준비 상태를 판단합니다.
기록된 씬이 없어져도 다른 씬을 임의로 시작 씬으로 선택하지 않습니다.
이 타입은 `IAuthBackend.AuthenticateAsync(AuthRequest, CancellationToken)`를 구현합니다.
취소 토큰을 전달하고 서버 검증이 완료된 경우에만 `AuthResponse.Success(subjectId)`를 반환하세요.
실패는 `AuthResponse.Failure(errorCode)`로 반환합니다. 빈 subject ID는 성공으로 만들 수 없습니다.
요청의 `Payload`는 미확정 연결부이며 자격 증명 형식·기기 인증 방식은 프로젝트에서 정의합니다.
Unity API를 호출하는 UI 이벤트는 Unity 메인 스레드에서 발생시켜야 합니다.

```csharp
public sealed class ProjectAuthUI : UnityEngine.MonoBehaviour, ClassLink.Unity.Auth.IAuthUI
{
    public event System.Action<ClassLink.Unity.Auth.AuthRequest> Submitted;
    public event System.Action CancelRequested;
    public void Submit(string payload) => Submitted?.Invoke(new ClassLink.Unity.Auth.AuthRequest(payload));
    public void Cancel() => CancelRequested?.Invoke();
    public void ShowState(ClassLink.Unity.Auth.AuthState state, ClassLink.Unity.Auth.AuthResponse response)
    {
        // 프로젝트의 VR UI에 대기/오류/재시도 상태를 표시합니다.
        // 오류 코드는 표시용 문구로 매핑하고 요청 Payload를 로그에 쓰지 마세요.
    }
}
```

개발용 성공 시뮬레이터를 추가한다면 반드시 Editor 전용 asmdef에 두고 플레이어 빌드 전에 설정에서 해제하세요.
빌드 검증은 Editor 전용 백엔드가 설정에 연결되어 있으면 빌드를 차단합니다.
실제 플레이어에 들어가는 백엔드가 미구현 상태에서 성공을 반환해서는 안 됩니다.

## 빌드

Unity 6 Build Profile은 전역 씬 목록을 쓰거나 자체 씬 목록으로 override할 수 있습니다.
SDK는 `EditorBuildSettings.globalScenes`와 각 Profile의 `overrideGlobalScenes/scenes`를 구분합니다.
활성 Profile 검증은 `GetScenesForBuild()`를 사용합니다.
일반 빌드 및 커스텀 `BuildPipeline.BuildPlayer`에서는 `BuildPlayerProcessor.PrepareForBuild`의
**실제 `BuildPlayerOptions.scenes`**를 검증합니다. 잘못된 목록을 빌드 시 조용히 고치지 않고 실패시킵니다.
빈 목록, AuthScene 0번 누락, 중복 씬, 누락된 씬 에셋, 개발사 씬 누락은 빌드 오류입니다.
AuthScene을 첫 항목으로 전달한 경우 Unity의 씬 빌드 순서에 의해 빌드 인덱스 0이 됩니다.
커스텀 빌드 스크립트는 `AuthSetup.EffectiveScenes()` 또는 동일한 올바른 전체 씬 목록을 전달하세요.

AuthScene은 명시적 씬 목록으로 포함됩니다. 설정은 Assets의 `Resources/ClassLink/AuthSettings`에서 로드되며,
백엔드 에셋은 설정 참조로, UI와 필수 리소스는 AuthScene의 씬 참조로 빌드에 포함됩니다.
동일한 Resources 경로의 설정 중복은 빌드에서 차단합니다.

빌드는 Unity의 기본 **Build Profiles / Build**를 사용합니다. SDK 전용 빌드 메뉴는 제공하지 않습니다.
Quest 배포를 위한 Android Build Support, SDK/NDK/OpenJDK, IL2CPP/ARM64,
XR 플러그인/OpenXR/Meta, 패키지 ID/API/서명은 SDK 통합 담당자가 배포 프로젝트에 준비합니다.
이번 변경은 서버 방식이나 VR 입력/XR 설정을 임의로 결정하지 않습니다.

## 검증

Unity Test Framework가 있는 Unity 6.3 프로젝트의 manifest에 다음 항목을 추가하고 Test Runner의 EditMode를 실행합니다.

```json
"testables": ["classlink.unity.auth"]
```

테스트는 씬 정규화의 멱등성/콘텐츠 보존, 잘못된 실제 빌드 목록 거부, 패키지 씬의 컨트롤러 참조,
미구현 백엔드 실패, 중복 요청 차단, 취소 후 늦은 성공 무효화, 예외/null 실패를 검사합니다.

저장소의 보조 패키지 검증 (Python, Unity 불필요):

```powershell
python modules/auth/verification/verify_package.py
```

패키지 검증은 JSON, asmdef 분리, meta/GUID 고유성, YAML 컨트롤러 참조를 검사합니다.

검증 프로젝트: `modules/auth/samples/ClassLinkUnityAuth_Validation` (Unity **6000.3.23f1**).
2026-12-02에 Runtime/Editor/테스트 전체 Unity 컴파일 및 **14개 테스트 통과**를 확인했습니다.
패키지 7개 테스트 외에 샘플의 7개 통합 테스트가 실제 Play 모드 성공·실패 흐름,
전환 후 관리자만 유지, 전역·별도 Profile 씬 목록 자동 복원, Editor 전용 백엔드 빌드 차단,
설정 UI/메뉴 미등록 및 메뉴 없는 최초 자동 초기화를 검증합니다.
씬 내부 UI 연결·중복 차단·전환 후 UI 제거와 기록된 시작 씬 누락 시 재선택 금지도 검사합니다.
샘플은 ClassLink/Validation 메뉴도 등록하지 않습니다. Test Runner에서 패키지/샘플 테스트를 실행하거나
SDK 담당자가 `ClassLinkValidation.Run`을 자동화 진입점으로 사용합니다. 결과는 `Logs/ClassLinkAuthTests.xml`에 기록합니다.
검증 진입점은 샘플의 main 씬을 개발사 시작 씬으로 적용하고 백엔드/UI를 비우므로 검증 전용 프로젝트에서 사용하세요.
2026-12-01의 빌드 검증에서는 실제 `BuildPipeline.BuildPlayer`에 AuthScene 없는 목록을 전달했을 때 SDK가 빌드를 차단했고,
정상 목록으로 **Android ARM64/IL2CPP APK 생성 성공**을 확인했습니다.
생성물은 샘플의 `Builds/ClassLinkAuthValidation.apk`이며 빌드/음성 검증 로그는 `Logs`에 있습니다.
APK의 ARM64 `libil2cpp.so`/`libunity.so`와 Android manifest를 확인했고,
스트리핑된 플레이어 어셈블리에 SDK Editor/테스트 어셈블리가 포함되지 않음을 확인했습니다.

Quest 실기 실행은 **미실행**입니다. 남은 수동 검증:

- 별도의 실제 앱에 설치하고 기존 콘텐츠 및 활성 Profile의 UI 조작과 함께 확인.
- override Profile을 활성화한 정상 Android 빌드 및 커스텀 빌드 파이프라인과의 통합 확인.
- 실제 서버 백엔드와 VR UI를 연결해 요청/취소/재시도 및 씬 수명을 확인.
- Domain/Scene Reload 옵션별 반복 Play 및 Quest 기기 테스트.

## 제한 사항

이 SDK는 앱의 시작 흐름을 제공합니다. 클라이언트 씬 진입 자체는 보안 경계가 아닙니다.
서버의 권한 검사와 데이터 접근 검증은 별도로 구현해야 합니다.
**정적 생성자, RuntimeInitializeOnLoadMethod, preloaded asset 등 전역 초기화 코드는 인증 전에 실행될 수 있습니다.**
개발사 기능의 민감한 초기화와 서버 접근은 인증 상태를 확인하도록 구현하세요.
개발사 코드가 임의로 씬을 로드하는 동작까지 SDK가 가로채지 않습니다.
리소스 설정이나 패키지 에셋 삭제, 읽기 전용 Profile, 외부 코드와의 씬 목록 정책 충돌은 복구가 필요할 수 있습니다.

API 기준: [Unity 6.3 Build Profile 씬 목록](https://docs.unity.com/en-us/engine/6000.3/manual/building-and-publishing/build-settings/build-profile-scene-list),
[BuildPlayerContext.BuildPlayerOptions](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/build/buildplayercontext/buildplayeroptions),
[EditorBuildSettings](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/editorbuildsettings).
