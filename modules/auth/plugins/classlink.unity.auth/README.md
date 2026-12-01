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

## 설정 적용

1. 개발사 시작 씬을 프로젝트 `Assets`에 저장합니다.
2. **ClassLink > Auth > Settings** 또는 **Project Settings > ClassLink Auth**를 엽니다.
3. 개발사 시작 씬, 선택적인 `AuthBackendProvider` 에셋과 `IAuthUI` 프리팹을 지정합니다.
4. **초기 설정 / 변경 적용**을 누릅니다.
5. 별도 씬 목록을 쓰는 각 Build Profile에도 개발사 시작 씬을 활성화합니다.
6. **활성 Build Profile 검증**을 실행합니다.

**설정 적용 시 기존 씬 인덱스가 변경됩니다.** AuthScene을 활성 상태로 목록의 0번에 삽입합니다.
기존 `LoadScene(0)` 등의 하드코딩은 수정하고 씬 경로 또는 GUID 기반 설정을 사용하세요.
개발사 시작 씬은 `Assets/ClassLink/Resources/ClassLink/AuthSettings.asset`에 별도로 저장합니다.
백엔드/UI 참조도 같은 에셋에 저장합니다. 이 파일과 생성된 폴더의 `.meta`를 프로젝트 저장소에 커밋하세요.
SDK 패키지 안에는 프로젝트별 설정을 쓰지 않습니다. 인증 정보나 비밀 키를 설정 에셋에 저장하지 마세요.

설정 적용 후 전역 목록 및 `Assets` 아래 모든 Build Profile의 override 씬 목록에서 AuthScene의
이동·목록 삭제·비활성화·중복을 자동 복원합니다. 전역 변경 이벤트와 1초 주기 Profile 점검을 사용합니다.
재진입 가드와 동일성 비교로 이벤트 재귀와 불필요한 반복 저장을 방지합니다.
다른 씬의 순서·활성 상태는 유지합니다. 초기 적용 때 전역 목록에 없는 개발사 씬만 추가합니다.
이미 등록되어 있으나 비활성화된 개발사 씬은 직접 활성화해야 합니다.
씬 목록 삭제와 패키지 파일 자체 삭제는 다릅니다. 패키지 AuthScene 또는 `.meta` 삭제는 패키지를 복구해야 하며 빌드는 실패합니다.

Editor Play 시작 씬도 AuthScene으로 지정합니다. 개발사 씬 GUID로 경로를 추적해 씬 이동을 반영합니다.
Play 중/빌드 중에는 목록을 수정하지 않습니다. SDK 제거 시 설정 에셋과 빌드 목록의 AuthScene 항목을 제거하고
`EditorSceneManager.playModeStartScene`도 프로젝트 정책에 맞게 재설정하세요.

## Runtime 동작

- 패키지 `Runtime/Scenes/AuthScene.unity`의 `AuthSceneController`가 시작합니다.
- 전용 빈 루트에 `AuthStateManager`를 만들고 그 객체만 `DontDestroyOnLoad`로 유지합니다.
- UI 프리팹이 있으면 AuthScene 아래에 생성하고 `Submitted`/`CancelRequested`를 연결합니다.
  프리팹 계층에는 `IAuthUI` 구현 MonoBehaviour가 정확히 하나 있어야 합니다.
  이벤트 구독은 생성 후 이뤄지므로 UI는 `Awake`/`OnEnable`에서 제출하지 말고 사용자 입력 또는 이후 프레임에 제출하세요.
- UI가 없으면 빈 `AuthRequest`로 한 번 시도합니다. 미지정 백엔드는 실패하고 AuthScene에 남습니다.
- 실패·예외·null 응답·취소 시 개발사 씬을 로드하지 않습니다. UI에서 실패 후 재제출할 수 있습니다.
- 동시 제출을 차단하고 취소된 이전 요청의 늦은 성공 응답을 무시합니다.
  취소는 결과 무효화이며, 네트워크 중단은 백엔드의 CancellationToken 지원에 달려 있습니다.
- 성공하면 설정한 전체 씬 경로가 빌드에 있는지 확인한 뒤 `LoadSceneMode.Single`로 로드합니다.
  AuthScene 컨트롤러와 UI는 씬과 함께 제거되고 인증 상태만 유지됩니다.
  완료된 요청의 백엔드 참조를 상태 관리자 필드에 보관하지 않습니다.

AuthScene은 컨트롤러만 포함합니다. 카메라·Canvas·XR 리그·입력 시스템·리소스 디자인은 제공하지 않으므로
기본 상태에서는 화면이 비어 있을 수 있습니다. 필요한 XR 리그와 인증 UI는 프로젝트 UI 프리팹에 구성하세요.
프리팹/백엔드 구현에서 직접 영속화를 추가하면 그 객체의 수명은 구현자의 책임입니다.
기존 콘텐츠 GameObject를 탐색하거나 비활성화·수정하지 않습니다.

`AuthStateManager.Instance.State`, `.Response`, `.Changed`로 결과를 읽을 수 있습니다.
SDK가 생성한 영속 객체는 관리자 하나이며, 응답에는 subject ID와 오류 코드만 저장합니다.
로그아웃·토큰 갱신·세션 복원·시간 제한·네트워크 재시도 정책은 아직 구현하지 않았습니다.

## 백엔드와 UI 확장

`Assets`에 `AuthBackendProvider` 파생 ScriptableObject를 구현하고 에셋으로 만들어 설정에 연결합니다.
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
참조하는 백엔드 에셋과 UI 프리팹/의존 리소스도 직렬화 참조로 빌드에 포함됩니다.
동일한 Resources 경로의 설정 중복은 빌드에서 차단합니다.

**ClassLink > Auth > Build Quest APK**:

1. Unity Android Build Support와 SDK/NDK/OpenJDK를 설치합니다.
2. Android/Quest Build Profile로 전환하고 IL2CPP, ARM64를 설정합니다.
3. 프로젝트에 맞는 XR 플러그인/OpenXR/Meta 설정, 패키지 ID, 최소 API, 서명 등을 설정합니다.
4. 메뉴에서 APK 저장 위치를 선택합니다.

메뉴는 활성 Profile의 씬 목록을 사용하고 APK 모드를 잠시 적용한 후 원래 AAB 설정을 복구합니다.
XR 플러그인 설치나 Android/입력/렌더링 설정을 자동 결정하지 않습니다. 이 메뉴는 Quest 하드웨어 호환성을 인증하지 않습니다.
활성 Profile의 플랫폼별 Player Settings/서명 등 최종 결과는 실제 장치로 확인하세요.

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
2026-12-01에 Runtime/Editor/테스트 전체 Unity 컴파일 및 **10개 테스트 통과**를 확인했습니다.
패키지 6개 테스트 외에 샘플의 4개 통합 테스트가 실제 Play 모드 성공·실패 흐름,
전환 후 관리자만 유지, 전역·별도 Profile 씬 목록 자동 복원, Editor 전용 백엔드 빌드 차단을 검증합니다.
샘플의 **ClassLink > Validation > Run SDK Tests**로 재실행하며 결과는 `Logs/ClassLinkAuthTests.xml`에 기록합니다.
이 메뉴는 샘플의 main 씬을 개발사 시작 씬으로 적용하고 백엔드/UI를 비워 검증하므로 검증 전용 프로젝트에서 사용하세요.
실제 `BuildPipeline.BuildPlayer`에 AuthScene 없는 목록을 전달했을 때 SDK가 빌드를 차단했고,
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
