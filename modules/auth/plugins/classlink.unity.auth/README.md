# ClassLink Unity Auth

Unity 6.3 (6000.3) UPM 패키지 `classlink.unity.auth`. Runtime 어셈블리는 `ClassLink.Unity.Auth`입니다.

**빌드 0번 AuthScene → 인증 성공 → 빌드 1번 앱 시작 씬** 규칙을 사용합니다.
실제 서버/인증 방식/VR 입력/UI 디자인은 미구현이며 미설정 백엔드는 항상 인증 실패를 반환합니다.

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
성공은 서버 검증 후 AuthResponse.Success(subjectId), 실패는 AuthResponse.Failure(errorCode)로 반환합니다.
취소 토큰을 지원하고 자격 증명/Payload를 로그에 기록하지 마세요.

IAuthUI 구현 MonoBehaviour는 AuthScene 내부 루트 또는 자식에 하나 배치합니다.
컨트롤러가 Start에서 Submitted/CancelRequested를 구독하고 ShowState로 결과를 전달합니다.
Awake/OnEnable에서 제출하지 말고 사용자 입력이나 이후 프레임에 제출하세요.
UI가 여러 개면 인증을 중단하며 다른 씬의 UI는 연결하지 않습니다.
UI를 찾는 과정에서 다른 객체를 비활성화하거나 변경하지 않습니다.
UI가 없으면 빈 요청으로 한 번 시도합니다. 현재 기본 AuthScene은 UI/XR 리그가 없는 연결부입니다.

개발용 성공 시뮬레이터는 Editor 전용으로 제한합니다. 실제 AuthScene에 Editor 백엔드가 직렬화되어 있으면 빌드를 차단합니다.
샘플 테스트는 플레이 중에만 테스트 백엔드를 주입하고 패키지 씬을 수정하지 않습니다.
SDK 리소스는 AuthScene의 직렬화된 씬/에셋 참조로 빌드에 포함합니다.

## 빌드와 검증

Unity 기본 Build Profiles / Build를 사용합니다. Android Build Support/SDK/NDK/OpenJDK,
Quest용 IL2CPP/ARM64, XR 플러그인/입력/API/서명은 SDK 통합 담당자가 준비해야 합니다.
SDK가 VR 입력 방식이나 XR 패키지를 임의로 결정하지 않습니다.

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

2026-12-02 Unity 컴파일 및 16개 테스트 통과:, 인증/취소/UI 수명, 현재 1번으로 재정렬한 씬 실행,
빈/비활성 목록의 안내와 빌드 차단, 실행 중 1번 누락 차단, 전역/Profile 자동 복원.
12/01에는 실제 잘못된 빌드 목록 차단과 Android ARM64/IL2CPP APK 생성을 확인했습니다.
이번 씬 정책 변경 후 APK 및 Quest 실기 검증은 아직 수행하지 않았습니다.

정적 생성자/RuntimeInitializeOnLoadMethod/preloaded asset 등 전역 초기화는 인증 전에 실행될 수 있습니다.
이 SDK의 씬 진입 흐름은 보안 경계가 아니며 서버 권한 검증을 별도로 구현해야 합니다.
개발사 코드의 임의 씬 로드까지 가로채지 않습니다.
