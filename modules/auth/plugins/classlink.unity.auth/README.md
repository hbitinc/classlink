# ClassLink Unity Auth

Unity 6.3 (6000.3) UPM 패키지 `classlink.unity.auth`. Runtime 어셈블리는 `ClassLink.Unity.Auth`입니다.

코드는 Runtime/Scripts, Editor/Scripts, Tests/Editor/Scripts에 둡니다.
런타임 리소스는 Runtime/Data 아래 Scenes/Prefabs/Input/Images/Fonts/Materials로 구분합니다.
폴더 이동 시 기존 에셋과 스크립트의 meta GUID를 유지했습니다.

**빌드 0번 AuthScene → 인증 성공 → 빌드 1번 앱 시작 씬** 규칙을 사용합니다.
Figma 기반의 Quest용 World Space UGUI 인증 화면을 AuthScene에 포함합니다.
실제 서버/인증 방식/라이선스 정책은 미구현이며 미설정 백엔드는 항상 인증 실패를 반환합니다.

## 설치와 사용

Unity Package Manager의 Install package from disk에서 이 폴더의 package.json을 선택합니다.
프로젝트별 서버 주소나 UI 선택을 위한 메뉴/Project Settings 화면은 제공하지 않습니다.
SDK는 AuthScene을 활성 상태의 0번으로 자동 등록하고 이동·삭제·비활성화·중복 등록을 복원합니다.
Unity 6의 전역 씬 목록과 Assets 아래 별도 Build Profile 목록을 처리합니다.
Editor Play 시작 씬도 AuthScene으로 지정합니다.

**AuthScene 삽입으로 기존 씬 인덱스가 변경됩니다.** 복원 시 Console에 안내하며 다른 콘텐츠 객체는 변경하지 않습니다.
첫 번째 활성 콘텐츠 씬이 빌드 인덱스 1이 되고 인증 후 실행됩니다. 체크 해제된 씬은 인덱스에 포함되지 않습니다.
과거에 기록한 시작 씬이나 GUID는 없으며 현재 빌드 목록이 실행 대상을 결정합니다.

### 1번 씬이 없다는 안내가 나오면

1. 앱의 시작 화면을 담은 씬을 열고 저장합니다.
2. File > Build Profiles > Scene List에서 Add Open Scenes를 누르거나 저장한 씬을 끌어 넣습니다.
3. 그 씬의 체크박스를 켜고 AuthScene 바로 다음의 첫 번째 활성 씬으로 배치합니다.
4. 별도 씬 목록을 쓰는 Build Profile은 해당 프로필 목록에도 등록합니다.

씬이 누락되면 Editor Console에 위 등록 방법을 안내합니다. 매 초 같은 경고를 반복하지 않습니다.
빌드에서 실제 씬 배열에 1번이 없으면 같은 안내와 함께 빌드를 중단합니다.
실행 중에도 1번이 없으면 인증과 전환을 중단합니다. SDK는 임의의 씬을 골라 넣지 않습니다.

## 내부 구조

AuthSettings 에셋, 시작 씬 경로/GUID 저장, 초기화 완료 플래그, 별도 UI 프리팹 설정은 없습니다.
백엔드는 AuthSceneController의 내부 직렬화 참조로 연결하고 UI는 AuthScene에 배치합니다.
이전 샘플에서 자동 생성했던 Assets/ClassLink/Resources/ClassLink/AuthSettings.asset과 관련 빈 폴더는 제거했습니다.
다른 기존 프로젝트를 갱신할 때도 해당 구형 생성 에셋을 제거하세요. 같은 폴더의 개발사 리소스는 보존해야 합니다.

AuthSetup은 Editor 전용으로 유지합니다. 필요한 역할은 AuthScene 설치/복원, Profile 처리,
Play 시작 씬 지정, 1번 누락 안내뿐입니다. 수동 Apply, 설정 에셋 생성, 시작 씬 선택/저장 역할은 제거했습니다.
런타임 플레이어에는 AuthSetup과 Editor 코드가 포함되지 않습니다.

Runtime은 AuthScene에서 별도의 빈 루트 AuthStateManager만 DontDestroyOnLoad로 유지합니다.
인증 실패·취소·예외·null 응답에서는 앱 씬으로 넘어가지 않습니다.
성공 시 SceneManager.LoadSceneAsync(1, LoadSceneMode.Single)로 이동하고 AuthScene/UI는 제거됩니다.
동시 요청 차단, 취소 후 재시도, 취소를 무시한 백엔드의 늦은 응답 무효화를 처리합니다.
State/Response/Changed로 상태를 읽을 수 있습니다. 로그아웃/토큰 갱신/세션 복원/자동 재시도/시간 제한은 범위 밖입니다.

## 백엔드와 UI 확장 (SDK 담당자)

AuthBackendProvider 파생 ScriptableObject가 IAuthBackend.AuthenticateAsync를 구현합니다.
SDK 담당자가 AuthScene의 컨트롤러에 백엔드 참조를 직렬화합니다. 일반 사용자 Inspector에는 이 선택지를 노출하지 않습니다.
미지정 시 UnconfiguredAuthBackend가 backend_not_configured 실패를 반환합니다.
요청 Payload 형식, 실제 서버 주소/인증 방식은 프로젝트에 맞게 구현해야 합니다.
프로젝트별 백엔드 설정 에셋은 패키지 밖 Assets 아래에 저장하고 SDK 패키지에 서버 주소나 자격 증명을 넣지 마세요.
성공은 서버 검증 후 AuthResponse.Success(subjectId), 실패는 AuthResponse.Failure(errorCode)로 반환합니다.
취소 토큰을 지원하고 자격 증명/Payload를 로그에 기록하지 마세요.

IAuthUI 구현 MonoBehaviour는 AuthScene 내부 루트 또는 자식에 하나 배치합니다.
컨트롤러가 Start에서 Submitted/CancelRequested를 구독하고 ShowState로 결과를 전달합니다.
Awake/OnEnable에서 제출하지 말고 사용자 입력이나 이후 프레임에 제출하세요.
UI가 여러 개면 인증을 중단하며 다른 씬의 UI는 연결하지 않습니다.
UI를 찾는 과정에서 다른 객체를 비활성화하거나 변경하지 않습니다.
UI가 없으면 빈 요청으로 한 번 시도합니다. 기본 AuthScene에는 AuthUI.prefab 인스턴스, HMD 추적 카메라,
EventSystem이 들어 있습니다. 별도의 UI 선택이나 프리팹 설정은 필요하지 않습니다.

## Quest UGUI 화면

Runtime/Data/Prefabs/AuthUI.prefab은 편집 가능한 실제 UGUI Button/Text/레이아웃과 둥근 사각형 메시로 구성합니다.
화면 전체를 이미지로 붙이지 않습니다. Figma의 설명·주석·관리자 웹 화면은 포함하지 않았습니다.
입력 전/6자리 입력 완료/확인 중/성공/잘못된 코드/수량 초과/네트워크 오류/오프라인 안내/
갱신 필요/사용기간 만료/코드 안내/종료 확인을 구현합니다. 미설정 백엔드용 서비스 연결 오류 화면도 제공합니다.
인증코드 입력은 사용자 결정에 따라 **6자리**입니다. 초기화·삭제·도움말·돌아가기·재시도를 연결합니다.

Canvas는 World Space, 기준 해상도 1920×1080, 배율 0.0025입니다.
HMD 추적이 시작되면 최초 시선의 수평 방향 3m 앞, 눈높이에 한 번 배치하고 월드에 고정합니다.
카메라에 계속 붙어 움직이는 방식이 아닙니다. 기준 숫자 버튼은 0.375×0.175m입니다.
최종 거리·가독성·클릭 정확도는 Quest 실기에서 확인해야 합니다.

카메라의 TrackedPoseDriver는 자신이 활성화/해제하는 일반 XRHMD 위치·회전·추적 유효 상태 액션을 사용합니다.
Canvas에는 GraphicRaycaster와 TrackedDeviceRaycaster를 함께 배치합니다.
EventSystem의 InputSystemUIInputModule과 AuthUI.inputactions는 Unity 기본 UI 액션을 연결합니다.
마우스/키보드/게임패드 및 일반 XRController pose/trigger 바인딩은 연결부로 제공하며,
AuthScene에는 좌우 컨트롤러 프록시, 레이, 커서와 버튼 hover/press 표시를 포함합니다.
컨트롤러로 버튼을 가리킨 뒤 검지 트리거로 클릭합니다. 녹색은 클릭 가능한 대상, 노란색은 누르는 중입니다.
Input System UI 모듈의 실제 hit 결과를 시각화하므로 보이는 커서와 클릭 대상이 같습니다.
OpenXR의 aim pose(pointerPosition/pointerRotation)가 있으면 사용하고, Oculus XR의 일반 device pose로 fallback합니다.
기기 연결/해제와 추적 손실에 맞춰 입력을 해제하며 추적이 없는 컨트롤러는 보이지 않는 버튼을 누를 수 없습니다.
특정 Meta SDK API나 XR Interaction Toolkit, 핸드 트래킹은 사용하지 않습니다.
AuthXRPointerRig는 UI 입력 액션을 씬별로 복제하여 원본 에셋과 개발사 입력 맵을 변경하지 않습니다.
SDK UI 모듈은 각 포인터를 독립적으로 유지해 마우스 입력이 정지한 XR 포인터를 지우지 않게 합니다.
위치·회전은 활성화 시 현재 상태를 확인하고, 클릭은 새 입력을 기다려 씬 전환 시 눌린 트리거가 전달되지 않게 합니다.
카메라/포인터/EventSystem 및 복제 액션은 씬과 함께 제거되며 XR 런타임을 초기화·중지·재중심하지 않습니다.
SDK 통합 담당자는 선택한 Quest XR 런타임과 앱 시작 시 XR 초기화를 준비해야 합니다.
Input System 1.20.0과 UGUI 2.0.0이 패키지 의존성이며 Active Input Handling은 Input System을 지원해야 합니다.
XR 플러그인/Android XR 초기화/기기 interaction profile은 이 패키지가 설치하거나 변경하지 않습니다.
검증 프로젝트에는 Oculus XR Plugin/OpenXR 두 경로를 별도로 구성하는 개발 자동화가 있습니다.
각 경로는 하나의 Android 로더와 앱 시작 시 XR 초기화를 사용하며 기본 저장 상태는 OpenXR입니다.
SDK 자체는 특정 provider API를 호출하지 않고 공통 HMD/Input System 데이터를 사용합니다.
Oculus/OpenXR 구성과 검사 결과는 검증 프로젝트 README 및 저장소 verification/REVIEW.md를 참고하세요.

AuthUGUIView.ShowState는 IAuthUI 어댑터입니다. 요청 Payload에 6자리 코드를 전달합니다.
invalid_code/capacity_exceeded/network_error/offline_expired/subscription_expired는 화면 분기를 위한 예시 오류 코드이며
서버 계약이 아닙니다. 실제 백엔드 어댑터가 결과를 적절히 변환해야 합니다.
오프라인 화면이나 성공 화면을 ShowScreen으로 표시하는 것만으로 인증 상태가 바뀌지 않습니다.
IAuthContinueUI.ContinueRequested도 상태 관리자의 실제 인증 성공을 다시 확인하며, 실패 중에는 씬 전환하지 않습니다.
기존 정책대로 인증 성공 즉시 1번 씬으로 자동 전환하므로 성공 화면이 오래 유지되지는 않습니다.
오프라인 권한 검증·만료 계산·캐시는 미구현입니다. 프리뷰의 학교명/콘텐츠명/남은 2일은 Editor 샘플 문구뿐입니다.
종료 확인 화면은 Figma대로 인증 화면으로 돌아가는 버튼만 제공합니다. 실제 앱 종료 동작은 연결하지 않았습니다.

Noto Sans KR Regular/Bold 폰트 데이터를 포함하므로 Quest OS 폰트에 의존하지 않습니다.
라이선스와 원본 출처는 [UI 리소스 안내](Runtime/Data/RESOURCES.md)를 참고하세요.
SDK 개발자가 원본 레이아웃을 다시 생성할 때는 Editor 전용 AuthUIAuthoring.Build를 사용합니다.
일반 설치 시 생성기를 실행하거나 패키지에 쓰지 않으며 이미 저장한 씬/프리팹/입력 액션을 사용합니다.
수동 프리팹 수정 후 생성기를 실행하면 해당 UI가 다시 생성되므로 둘 중 하나를 수정 원본으로 정해 관리하세요.

SDK의 성공 시뮬레이터는 Editor 전용입니다. 실제 AuthScene에 Editor 백엔드가 직렬화되어 있으면 빌드를 차단합니다.
사용자가 요청한 예외로 전용 Validation 프로젝트의 Development Demo APK만 항상 성공하는 테스트 백엔드를 주입할 수 있습니다.
이는 빌드 중 씬 복사본에만 적용하며 SDK 원본 AuthScene과 일반 APK의 미설정 백엔드는 계속 실패합니다.
샘플 테스트는 플레이 중에만 테스트 백엔드를 주입하고 패키지 씬을 수정하지 않습니다.
SDK 리소스는 AuthScene의 직렬화된 씬/에셋 참조로 빌드에 포함합니다.

## 빌드와 검증

Unity 기본 Build Profiles / Build를 사용합니다. Android Build Support/SDK/NDK/OpenJDK,
Quest용 IL2CPP/ARM64, XR 플러그인/입력/API/서명은 SDK 통합 담당자가 준비해야 합니다.
이 SDK의 Android 빌드 성공만으로 Quest XR 런타임 연결까지 검증되는 것은 아닙니다.

BuildPlayerProcessor에서 실제 BuildPlayerOptions.scenes를 검사하므로 커스텀 빌드 스크립트도
AuthScene을 0번, 앱 시작 씬을 1번에 포함해야 합니다. 빈 목록/1번 누락/잘못된 0번/중복/존재하지 않는 에셋은 빌드 오류입니다.
AuthScene을 처리할 때 컨트롤러 한 개와 플레이어에 포함 가능한 백엔드 타입인지도 확인합니다.

Unity Test Framework 프로젝트의 manifest에 testables: ["classlink.unity.auth"]를 추가하고 EditMode 테스트를 실행합니다.
검증 프로젝트는 modules/auth/samples/ClassLinkUnityAuth_Validation입니다.
샘플의 ClassLinkValidation.Run은 Editor 자동화 진입점이며 사용자 메뉴는 등록하지 않습니다.
결과는 Logs/ClassLinkAuthTests.xml에 기록합니다. 패키지 구조 검사는 아래와 같습니다.

```powershell
python modules/auth/verification/verify_package.py
```

검증 결과와 미검증 항목은 저장소의 modules/auth/verification/REVIEW.md에 기록합니다.
Editor 전용 AuthUIAuthoring.CaptureAllScreens는 현재 프리팹의 전체 상태를 Logs/AuthUI에 렌더링합니다.
개발용 Preview API는 UNITY_EDITOR에서만 컴파일되며 인증 성공을 반환하는 백엔드가 아닙니다.

정적 생성자/RuntimeInitializeOnLoadMethod/preloaded asset 등 전역 초기화는 인증 전에 실행될 수 있습니다.
이 SDK의 씬 진입 흐름은 보안 경계가 아니며 서버 권한 검증을 별도로 구현해야 합니다.
개발사 코드의 임의 씬 로드까지 가로채지 않습니다.
