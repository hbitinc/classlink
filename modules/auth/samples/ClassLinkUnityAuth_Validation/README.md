# ClassLink Auth 검증 프로젝트

Unity 6000.3.23f1. 로컬 `classlink.unity.auth`와 testables를 manifest에 연결합니다.
기본 씬은 AuthScene(0), Assets/_Project/Scenes/main.unity(1)입니다.
SDK 사용자용 ClassLink 메뉴/설정 페이지/시작 씬 설정 에셋은 없습니다.

## 확인하는 흐름

- 시작 패널 숨김, 저장 정보의 온라인 GetAuthStatus 유효 시 자동 main 진입.
- 만료는 재입력 안내, FAILED 등 기타 오류는 안내 → 종료 확인. 현재 API에는 정지 상태가 없습니다.
- SetAuth 성공은 암호화 저장 후 성공 화면에서 콘텐츠 시작하기를 기다림.
- 실패는 코드 유지/검은 배경의 빨간 한 줄 메시지 2초 표시.
- 오프라인 종료 시점은 인증 종료 시점에서 **오프라인 인증 완료 허용일 수를 뺀 값**.
- 오프라인 안내에서 콘텐츠 시작을 누를 때 시간 경계를 다시 검사.
- AuthScene의 카메라/입력/UI 제거 후 main의 독립 리그에서 버튼 조작.

SDK 실제 HTTP 어댑터는 URL/통신 규격/날짜 형식·시간대 확정 후 연결해야 합니다.
기본 미설정 백엔드는 실패합니다. 가상 장치와 메모리 저장소는 Editor 테스트에만 주입합니다.
실제 암호화 파일의 왕복/변조/다른 기기·앱/취소/교체도 별도 테스트합니다.
테스트 결과와 빌드 검사 범위는 ../../verification/REVIEW.md를 참고하세요.

## 실행과 자동화

Test Runner의 EditMode 또는 `ClassLinkValidation.Run()`을 사용합니다.
닫힌 프로젝트 CLI 예시는 다음과 같습니다. 비동기 테스트에 -executeMethod와 -quit을 함께 사용하지 마세요.

```text
-batchmode -projectPath <프로젝트> -runTests -testPlatform EditMode
-assemblyNames "ClassLink.Unity.Auth.Editor.Tests;ClassLink.Unity.Auth.Validation.Tests"
-testResults <결과경로>
```

열린 Editor에서는 Library/ClassLinkAuthValidation.request에 아래 값을 기록합니다.
컴파일/테스트/빌드가 끝나면 요청을 처리하고 파일을 제거합니다.

| 요청 | 동작 |
| --- | --- |
| tests | 전체 패키지/프로젝트 테스트 |
| packages | 변경된 로컬 UPM 패키지의 의존성 재확인 |
| backend-live | Android/Standalone에서 BACKEND_DEV만 제거. 서버 호출·Play 없이 라이브 설정으로 전환 |
| test:<전체 테스트 이름> | 선택 테스트 |
| ui | SDK UI/씬 재생성 후 테스트 |
| vr-setup | SDK UI 및 Validation main 리그 재생성 후 테스트 |
| capture-ui | 숨김/입력/성공/오프라인/만료/종료/일시 오류와 문구 변형을 Logs/AuthUI에 렌더 |
| xr-setup | 두 provider 구성을 검사하고 OpenXR 복원 |
| xr-openxr / xr-oculus | Android provider 구성 전환 |
| android-xr | 일반 Oculus/OpenXR APK 빌드 후 OpenXR 복원 |
| demo-build | Development Demo Oculus/OpenXR APK 빌드 후 OpenXR 복원 |
| android | 실제 잘못된 씬 목록 차단 검사 후 일반 Android 빌드 |

`vr-setup`은 이 검증 프로젝트의 main 씬을 다시 만듭니다. 수동 변경을 보존해야 할 때 실행하지 마세요.
자동화는 SDK 사용자 메뉴를 등록하지 않습니다. 결과는 Logs/ClassLinkAuthTests.xml에 저장합니다.
Library/Temp/Logs/Builds는 커밋하지 않습니다. UI 소스 PNG/OTF는 Git LFS 실제 바이너리를 받아야 합니다.

## Quest XR

XR Management 4.6.1, Oculus XR Plugin 4.5.6, OpenXR Plugin 1.16.1을 Validation에만 설치합니다.
Android는 한 번에 로더 하나만 사용하고 기본 저장 상태는 OpenXR입니다.
Initialize XR on Startup은 켜고 XRGeneralSettings가 수명을 관리합니다.
별도 Manager automaticLoading/Running은 꺼 중복 수명 관리를 피합니다.
SDK 패키지는 provider를 설치/선택하거나 XR을 초기화·종료·재중심하지 않습니다.

공통 설정은 IL2CPP/ARM64, Vulkan, Linear, 최소 API 29, GameActivity, Landscape Left,
모바일 URP HDR 끄기/Render Scale 1/MSAA 4x입니다.
Oculus는 Multiview, OpenXR는 Single Pass Instanced/Multi-view와 Meta Quest Support,
Oculus Touch/Touch Pro/Touch Plus interaction profile을 사용합니다. Quest 2/Pro/3/3S가 대상입니다.
Standalone XR은 자동 시작하지 않으며 Quest Link/PC VR은 별도 환경입니다.
Android OpenXR에서는 Hand Interaction Profile을 켜고 검증 앱의 Gradle 빌드에만 Quest 손 추적 권한과
선택 기능을 추가합니다. Oculus XR Plugin은 컨트롤러 회귀 검증용입니다. XRI와 Meta XR SDK는 사용하지 않습니다.

main 씬은 별도 XROrigin, HMD 카메라, 좌우 컨트롤러 프록시/레이/커서와 월드 UI를 갖습니다.
상태판에는 인증 상태와 카메라/리스너/EventSystem/PointerRig 개수, 남은 인증 컨트롤러 수를 표시합니다.
main 씬 버튼을 누르면 클릭 횟수가 증가합니다.
초록 포인터는 선택 가능, 노란색은 누르는 중입니다. 컨트롤러는 트리거, 손은 엄지와 검지 핀치로 선택합니다.
실기에서는 컨트롤러를 내려놓고 양손 각각 숫자 입력, 핀치 도중 추적 손실과 복귀, 컨트롤러 재전환,
인증 후 main 버튼 1회 클릭을 확인합니다. 같은 쪽에서 두 장치가 동시에 추적되면 컨트롤러가 우선합니다.
SDK 원본 입력 액션을 바꾸거나 인증 리그를 main으로 옮기지 않습니다.

## Development Demo APK

APK 이름은 소문자로 `classlink-auth-validation-{xr}-{환경}-v{SDK 버전}.apk` 형식을 사용합니다.
XR 종류는 `openxr`/`oculus`, 환경은 Android의 BACKEND_DEV 유무에 따라 `dev`/`live`입니다.
예: `classlink-auth-validation-openxr-live-v1.1.2.apk`.
SDK 버전은 설치된 패키지에서 읽으며 두 XR APK 내부의 앱 버전에도 적용합니다.
Demo 파일에는 XR 종류 다음에 `-demo`가 추가됩니다. 서버 환경 표기와 관계없이 Demo는 실제 API를 호출하지 않습니다.

Demo 앱 ID는 `com.withugames.classlink.auth.validation.demo`입니다.
CLASSLINK_AUTH_VALIDATION_DEMO와 DEVELOPMENT_BUILD가 모두 있을 때만 테스트 서버 대역을 포함합니다.
빌드 중 AuthScene 복사본에만 백엔드/000000 입력 준비/DEMO 문구를 주입합니다.
SDK 원본 씬의 backend는 비워 둡니다. 일반 APK와 암호화 저장 영역도 분리합니다.

신규 Demo는 연결이 있으면 000000이 준비됩니다. 인증하기 → 성공 화면의 콘텐츠 시작하기 → main 순서입니다.
다른 6자리도 Demo SetAuth에서는 성공합니다. Demo 날짜는 인증 시점부터 30일, 허용일 수는 7일이므로
오프라인 종료는 약 23일 후입니다. 실제 서버 계약이나 라이선스 데이터가 아닙니다.
이후 온라인 재실행은 캐시를 GetAuthStatus로 확인한 뒤 자동 main 진입합니다.
오프라인 재실행은 캐시와 오프라인 종료 시점에 따라 안내를 표시합니다.
새 설치에서 캐시도 인터넷도 없으면 인증코드 안내가 표시됩니다.
입력 화면부터 다시 검사하려면 기기의 Demo 앱 데이터를 지운 뒤 실행합니다.

일반 APK의 이름에는 -demo가 없으며 실제 ClassLink 서버의 성공 응답으로 인증합니다.
BACKEND_DEV가 있으면 개발 서버, 없으면 라이브 서버를 사용합니다. Demo는 실제 API를 호출하지 않습니다.
현재 기본 설정은 BACKEND_DEV가 없는 라이브 서버용이며 Auth 패키지 버전은 1.1.2입니다.
라이브 서버 준비 전에도 라이브 검증용 APK를 빌드할 수 있으며, 실제 서버 인증 검증은 준비 후 진행합니다.
이전 전달 APK는 개발 서버용으로 빌드된 파일이며 이 설정 변경으로 기존 APK가 바뀌지는 않습니다.
빌드 성공은 Quest 실기에서 양안 표시/HMD/좌우 입력/저장·재실행/오프라인 전환까지 확인했다는 뜻은 아닙니다.
