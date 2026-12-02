# ClassLink Auth 검증 프로젝트

Unity 6000.3.23f1. 로컬 SDK와 testables가 manifest에 연결되어 있습니다.
기본 빌드 목록은 AuthScene(0), Assets/_Project/Scenes/main.unity(1)입니다.
시작 씬 설정이나 AuthSettings 에셋은 없습니다. 1번을 재정렬하면 인증 후 대상도 바뀝니다.
ClassLink 메뉴/Project Settings 페이지는 제공하지 않습니다.

SDK 담당자는 Test Runner EditMode 또는 ClassLinkValidation.Run 자동화 진입점으로 테스트합니다.
이는 비동기 테스트이므로 -executeMethod와 -quit을 함께 사용하지 마세요.
닫힌 프로젝트 CLI 실행 예: -batchmode -projectPath <프로젝트> -runTests -testPlatform EditMode
-assemblyNames "ClassLink.Unity.Auth.Editor.Tests;ClassLink.Unity.Auth.Validation.Tests" -testResults <결과경로>.
결과는 Logs/ClassLinkAuthTests.xml에 기록합니다.

테스트는 인증 성공/실패, 취소/재시도/오래된 응답, UI 중복과 제거, 별도 Profile 자동 복원,
1번 씬 등록 안내, 비활성 씬 제외, 실행 중 1번 누락, 현재 재정렬된 1번 실행을 확인합니다.
테스트 백엔드/씬은 임시로 생성하고 종료 시 제거합니다. 실제 SDK AuthScene에는 성공 시뮬레이터를 저장하지 않습니다.
ClassLinkValidation.BuildAndroid 자동화는 잘못된 씬 배열 차단 후 정상 APK 생성을 실행합니다.
Logs/ClassLinkInvalidBuild.txt, Logs/ClassLinkAndroidBuild.txt, Builds/ClassLinkAuthValidation.apk를 사용합니다.
Library/Temp/Logs/Builds는 커밋하지 않습니다.

AuthScene에는 Figma 기반 6자리 입력 UGUI, World Space Canvas, HMD 추적 카메라 및 EventSystem이 포함됩니다.
추가 테스트는 패키지 폰트/로고/CanvasRenderer, 카메라 연결, 추적 장치의 UI 레이캐스트,
키패드/도움말/돌아가기/미설정 백엔드 실패, 화면 표시를 이용한 인증 우회 차단을 확인합니다.
기본 앱은 코드를 입력한 뒤 미설정 백엔드 오류 화면을 표시하며 사용자 씬으로 진행하지 않습니다.
서버/Quest 실기 입력 검증은 별도입니다. 상세 결과는 ../../verification/REVIEW.md를 참고하세요.

SDK 담당자용 AuthUIAuthoring.Build는 패키지 프리팹과 SDK 씬을 다시 생성합니다.
AuthUIAuthoring.CaptureAllScreens는 Logs/AuthUI에 13개 상태의 1920×1080 렌더와 레이아웃 좌표를 기록합니다.
Editor 실행 중 Library/ClassLinkAuthValidation.request에 tests, ui, capture-ui 또는 android를 기록하면
각각 테스트, UI 재생성 후 테스트, 상태 화면 캡처, Android 검증 빌드를 실행합니다.
실행 중 테스트/빌드/컴파일과 겹치면 끝난 뒤 처리하며 요청 파일은 자동 제거됩니다.
이는 전용 검증 프로젝트의 개발 자동화이며 SDK 사용자 메뉴나 설정을 만들지 않습니다.

## Quest XR 검증 구성

Unity 6.3의 권장 릴리스 버전으로 XR Plug-in Management 4.6.1, Oculus XR Plugin 4.5.6,
OpenXR Plugin 1.16.1을 프로젝트에 설치합니다. Auth SDK 패키지에는 이 provider 의존성을 추가하지 않습니다.
프로젝트별 XR 에셋은 Assets/XR 아래, 패키지 설치 기록은 Packages 아래에 저장합니다.
버전 기준은 Unity 6.3 공식 [Oculus](https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.xr.oculus.html),
[OpenXR](https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.xr.openxr.html),
[XR Management](https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.xr.management.html) 릴리스 문서입니다.

Android는 **Oculus 또는 OpenXR 로더 하나만 활성화**하며 기본 저장 상태는 OpenXR입니다.
프로젝트의 Initialize XR on Startup이 켜져 AuthScene 이전에 XR이 시작됩니다.
두 로더를 함께 체크해서 자동 fallback에 의존하는 방식은 검증 대상으로 사용하지 않습니다.
SDK는 개발사 프로젝트의 로더 선택·초기화 정책을 강제로 바꾸거나 씬 전환 때 XR을 종료하지 않습니다.
AuthScene에는 공통 Input System의 HMD 추적 카메라와 UGUI 입력 연결부를 그대로 사용합니다.
인증 후에는 개발사 씬의 XR 카메라/리그가 사용됩니다. 인증 카메라/UI/EventSystem은 유지되지 않습니다.

공통 Android 설정은 IL2CPP/ARM64, 최소 API 29, Vulkan, Linear, GameActivity, Landscape Left입니다.
모바일 URP는 HDR 끄기, Render Scale 1, MSAA 4x입니다.
Oculus는 Multiview, OpenXR는 Single Pass Instanced/Multi-view를 사용합니다.
OpenXR에는 Meta Quest Support와 Oculus Touch/Touch Pro/Touch Plus interaction profile을 활성화합니다.
대상 기기는 Quest 2/Pro/3/3S입니다. Quest 1은 현재 provider 버전의 지원 범위 밖입니다.
Editor의 Standalone XR 자동 시작은 꺼 두므로 일반 Play 및 EditMode 테스트는 기기 연결을 요구하지 않습니다.
Quest Link를 통한 PC VR 테스트는 별도의 PC provider/runtime 설정이 필요합니다.

SDK 담당자용 ClassLinkXRValidation.Configure/ValidateBoth/BuildBoth를 제공하며 메뉴는 등록하지 않습니다.
Unity의 스크립트 컴파일 완료 후 요청 파일에 다음 값을 기록할 수도 있습니다.

| 요청 | 동작 |
| --- | --- |
| xr-setup | 두 provider 설정을 각각 검증하고 OpenXR를 활성 상태로 저장 |
| xr-openxr | Android OpenXR 구성 적용 |
| xr-oculus | Android Oculus 구성 적용 |
| android-xr | Oculus/OpenXR APK를 각각 빌드한 후 OpenXR 상태로 복원 |

APK는 Builds/ClassLinkAuthValidation-Oculus.apk와 ClassLinkAuthValidation-OpenXR.apk,
구성 검사 및 빌드 결과는 Logs/ClassLinkXRValidation-*.txt와 Logs/ClassLinkXRBuild-*.txt에 기록합니다.
이 설정 도구는 전용 Validation 프로젝트만 수정합니다. 개발사 프로젝트에는 배포하지 않습니다.
Oculus 검증은 Unity Oculus XR Plugin 경로를 의미하며 Meta XR All-in-One SDK/OVRInput 전용 흐름까지
설치·검증하는 것은 아닙니다. 좌우 컨트롤러 프록시/레이/커서를 제공하며 핸드 트래킹은 구현하지 않습니다.
두 경로의 빌드 성공과 별개로 Quest에서 양안 표시, 머리 추적, 포인팅/트리거 및 씬 전환을 확인해야 합니다.

## 인증 → 개발사 VR 씬 Demo

사용자 요청에 따라 전용 **Development Demo APK에서는 인증 버튼을 누르면 항상 성공**합니다.
실제 서버 인증이 아니며 SDK 패키지의 기본 백엔드와 일반 APK는 계속 실패합니다.
`CLASSLINK_AUTH_VALIDATION_DEMO`와 `DEVELOPMENT_BUILD`가 모두 있을 때만 데모 코드가 플레이어에 포함됩니다.
빌드 시 씬 복사본에만 백엔드/입력 준비/DEMO 문구를 주입하며 원본 AuthScene은 변경하지 않습니다.

`ClassLinkXRValidation.BuildDemoBoth()` 또는 요청 파일의 `demo-build`로 두 APK를 생성합니다.

- `Builds/ClassLinkAuthValidation-OpenXR-Demo.apk`
- `Builds/ClassLinkAuthValidation-Oculus-Demo.apk`

Demo 앱 ID는 `com.withugames.classlink.auth.validation.demo`입니다. 일반 검증 앱과 구분합니다.
시작 시 000000이 입력되어 있으므로 컨트롤러로 **인증하기**를 가리키고 검지 트리거를 누르세요.
다른 6자리도 성공합니다. 녹색 레이/커서는 클릭 가능한 대상, 노란색은 누르는 중을 뜻합니다.

인증 후 main 씬은 별도 XROrigin, HMD 카메라, 좌우 컨트롤러, UI 입력과 월드 Canvas를 사용합니다.
상태판에는 인증 상태와 카메라/리스너/EventSystem/포인터 리그 개수, 남은 AuthScene 컨트롤러 수를 표시합니다.
**main 씬 버튼 클릭 확인**을 눌러 main 자체 입력이 살아 있는지 클릭 횟수로 확인합니다.
AuthScene 카메라/컨트롤러/UI/입력 액션 복사본은 제거되고 인증 상태 관리자만 유지됩니다.
XR 런타임은 종료하거나 다시 초기화하지 않으며, 개발사 씬의 객체를 SDK가 변경하지 않습니다.

XRGeneralSettings가 프로젝트의 자동 시작/종료를 담당합니다. Manager의 별도 automaticLoading/Running은
중복 수명 관리를 피하도록 끄고 Android의 Initialize XR on Startup은 켜 둡니다.
XR Interaction Toolkit은 사용하지 않습니다. OpenXR aim pose가 있으면 사용하고 일반 Oculus device pose로 fallback합니다.

`vr-setup` 요청은 SDK UI와 Validation main 리그를 다시 생성한 뒤 전체 테스트를 실행합니다.
main은 검증 프로젝트 전용 생성 씬이므로 수동 편집 내용을 보존해야 할 때는 이 요청을 사용하지 마세요.
추가 XR 테스트는 가상 장치의 실제 Input System → UGUI 이벤트로 숫자 입력, 인증, 씬 교체,
main 버튼 입력과 추적 손실 차단을 검사합니다. 실제 Quest 런타임의 동작은 실기 확인이 필요합니다.
최종 전체 21개 테스트와 두 provider의 일반/Demo APK 4개 빌드가 통과했습니다.
일반 APK에서 Demo 타입/문구가 제외되고 기본 실패 코드가 유지됨을 IL2CPP metadata와 씬 데이터로 확인했습니다.
Logs/VR의 AuthPointer.png와 MainRig.png는 실제 입력 테스트 중 렌더한 확인 화면입니다.
