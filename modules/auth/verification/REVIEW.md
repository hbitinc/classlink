# Unity Auth SDK 리뷰

2026-12-02 / Unity 6000.3.23f1.

## 현재 규칙

- AuthScene은 활성 빌드 인덱스 0, 인증 후 대상은 실제 빌드 인덱스 1이다.
- 시작 씬 GUID/경로를 별도 저장하거나 빌드 때 캐시하지 않는다. 체크 해제된 씬은 인덱스에 포함되지 않는다.
- AuthSettings 클래스/에셋/생성 폴더, 초기화 플래그, UI 프리팹 설정, 사용자 설정/메뉴는 제거했다.
- 백엔드는 SDK AuthSceneController 내부 직렬화 참조, UI는 AuthScene에 배치한 IAuthUI를 사용한다.
- AuthSetup은 Editor에서 AuthScene 자동 등록/복원, Profile 처리, Play 시작 씬, 누락 안내만 담당한다.

## 초보 개발자 안내

실제 1번이 없으면 File > Build Profiles > Scene List의 Add Open Scenes 또는 씬 드래그,
체크박스 활성화, AuthScene 바로 다음의 첫 활성 콘텐츠 씬으로 배치하는 절차를 안내한다.
별도 Profile 목록에도 등록해야 함을 명시한다. SDK 전용 설정 페이지/메뉴는 만들지 않는다.
Editor의 지속적인 같은 경고는 억제하고, 빌드 시 실제 목록이 잘못되면 예외로 중단한다.
실행 중 누락도 인증/전환 실패로 처리한다.

## 요구사항 확인

| 항목 | 구현 |
| --- | --- |
| Unity 6.3 UPM/어셈블리 이름 | classlink.unity.auth, ClassLink.Unity.Auth Runtime/Editor 분리 |
| 인증 실패 보호 | 기본 백엔드 실패, null/예외/취소/늦은 응답 처리, 성공에만 Single 씬 전환 |
| 씬 수명 | 전용 빈 루트 상태 관리자만 유지, 컨트롤러/UI는 제거 |
| 씬 정책 | 전역 및 Assets 별도 Build Profile의 AuthScene 순서/활성/중복 복원, 재진입 가드 |
| 실제 빌드 목록 | BuildPlayerContext.BuildPlayerOptions.scenes에서 0번/1번/중복/에셋 존재 검증 |
| 백엔드/UI | AuthScene 직렬화/씬 참조, Editor 전용 성공 백엔드가 빌드 씬에 있으면 차단 |
| 콘텐츠 보존 | SDK AuthScene UI 탐색 외 개발사 콘텐츠 객체 비활성화/수정 없음 |
| 리소스 정리 | 제거한 클래스/생성 설정 및 meta 제거, 에셋/폴더 meta 및 씬 참조 검사 |
| Figma UI | 설명/관리자 화면을 제외한 12개 인증 상태를 실제 UGUI로 작성, 6자리 통일 |
| Quest 표시 연결 | World Space Canvas, HMD pose 카메라, 최초 추적 시 눈높이 3m 앞에 배치 |
| 입력 연결 | Input System UI 모듈, 좌우 컨트롤러 프록시/레이/커서, hover/press, 추적 장치 Raycaster |
| XR 수명 | XR 초기화/중지/재중심 없이 프로젝트의 런타임 유지, 씬별 카메라·입력 액션 제거 |
| 코드/리소스 분리 | Runtime/Scripts와 Runtime/Data, Data 하위 종류별 분류, 기존 GUID 보존 |
| 에셋 배포 | 씬 → 프리팹 → 로고/한글 폰트 직렬화 참조, PNG/OTF는 LFS, 폰트 OFL 포함 |

## UI 검토 및 수정

- 패널/키패드가 보이지 않던 커스텀 Graphic에 CanvasRenderer 필수 컴포넌트를 명시하고 프리팹을 다시 저장했다.
- Linear 프로젝트에서 어두운 색의 정밀도가 떨어지는 문제는 Canvas.vertexColorAlwaysGammaSpace로 보정했다.
- 일반 GraphicRaycaster에 더해 TrackedDeviceRaycaster를 배치했다. 추적 입력은 자식 라벨에서 부모 Button으로 이벤트를 전달한다.
- 활성화 주체가 없던 HMD 에셋 참조는 제거하고 TrackedPoseDriver가 직접 소유·활성화하는 액션으로 바꿨다.
  위치/회전과 추적 유효 상태를 함께 연결하고 실행 중 액션 활성화 여부를 검사한다.
- SDK 씬 재생성기는 Additive로 열고 닫아 기존 콘텐츠 씬의 저장하지 않은 변경을 다시 로드하지 않도록 했다.
- 성공/오프라인 화면 표시와 실제 인증 상태를 분리했다. 계속 버튼도 인증 성공을 검사하므로 화면만 바꿔서는 1번 씬으로 진행할 수 없다.
- 성공 뒤 자동 씬 전환 정책을 유지했다. Figma의 시작 버튼은 표시/연결되지만 클릭을 기다리도록 정책을 변경하지 않았다.
- 실제 런타임에 예시 학교명/콘텐츠명/오프라인 잔여 기간을 표시하거나 오프라인 권한을 부여하지 않는다.
- 종료 확인은 원본 UI에 있는 돌아가기만 연결했다. 실제 종료 동작은 원본에 버튼이 없어 구현하지 않았다.
- 미사용 런타임 SVG 중복은 제거하고 편집 원본을 verification/design으로 이동했다. 사용 폰트 두 종류와 로고 PNG만 런타임에 포함한다.

## 검증 범위

Unity Test Runner의 패키지 7개 + 샘플 14개, 총 21개 테스트가 통과했다. 다음을 확인한다.
- 기본 실패/성공, 취소 후 재시도 및 늦은 응답 무효화.
- 현재 1번으로 재정렬한 별도 씬이 실행되고 이전 main은 2번에 남는 경우의 전환.
- UI 중복 차단, 전환 후 UI/컨트롤러 제거와 관리자 한 개 유지.
- 빈/체크 해제된 목록의 1번 누락, 구체적 등록 안내, 빌드 차단 및 런타임 실패.
- 전역/별도 Profile 자동 복원, 메뉴/설정 페이지 없음.
- 실제 프리팹의 World Space 크기, CanvasRenderer/로고/로컬 폰트/카메라/EventSystem 참조.
- 추적 장치의 공간 레이캐스트 → UGUI 클릭 이벤트 → 숫자 입력, 초기화/삭제/도움말/돌아가기.
- 미설정 백엔드 오류 화면과 성공/오프라인 표시를 이용한 인증 우회 차단.
- OpenXR aim pose의 실제 트리거 이벤트로 인증 → main 전환, 정지한 컨트롤러의 위치 인계와 main 버튼 입력.
- 전환 후 카메라/리스너/EventSystem/포인터 리그 각 한 개, 인증 컨트롤러 제거, 상태 관리자 한 개 유지.
- 일반 Oculus pose fallback, 추적 손실 중 클릭 차단과 같은 컨트롤러의 추적 복귀 후 입력 재개.
- 원본 입력 에셋 불변, 씬 전환 시 이전 입력 액션 복사본 제거 및 누른 트리거의 자동 클릭 방지.

1920×1080 Editor 카메라로 12개 디자인 상태와 미설정 백엔드 화면 총 13개를 직접 렌더링했다.
Logs/AuthUI의 이미지와 레이아웃 좌표로 Figma의 크기/배치/문구/색상을 대조했다.
원본 배경/상태 패널/입력 칸/키패드/버튼은 실제 UGUI 메시이며 완성 화면 이미지를 붙이지 않는다.
메타/GUID/JSON·inputactions/어셈블리 분리/씬 및 필수 리소스 참조/LFS 실제 바이너리는 verify_package.py로 검사한다.

12/02 최종 UI/씬 정책 변경 후 실제 잘못된 빌드 목록이 SDK 콜백에서 차단되는 것을 다시 확인했다.
정상 목록의 Android ARM64/IL2CPP APK 빌드는 성공했다. XR 구성 전 UI 단독 검증 APK는 41,650,817바이트였으며
APK 내부 lib/arm64-v8a/libil2cpp.so와 libunity.so를 확인했다. Quest 실기는 미실행이다.
Library/Temp/Logs/Builds는 커밋하지 않으며 임시 테스트 씬/백엔드는 정리한다.

## 제한

실제 서버/라이선스 정책/오프라인 권한 검증/Quest 실기 입력은 연결·검증하지 않았다.
검증 프로젝트에는 아래 Oculus/OpenXR provider 구성을 추가했다. Android 빌드가 성공해도 실기 동작 검증을 의미하지 않는다.
일반 HMD pose와 컨트롤러 포인팅/트리거를 제공하며 Meta SDK 전용 입력, 핸드 트래킹은 포함하지 않는다.
실기에서 초기 눈높이/방향 배치, 가독성, 양안 표시, 추적 손실/재중심, 포인터 및 클릭 정확도를 확인해야 한다.
활성 custom override Profile 정상 Android 빌드, Domain/Scene Reload 비활성 조합,
외부 빌드 플러그인의 모든 조합도 미검증이다.
전역 초기화와 개발사 임의 씬 로드는 인증 전에 실행될 수 있으므로 서버 권한 검증이 별도로 필요하다.
세션 복원/로그아웃/토큰 갱신/자동 네트워크 재시도/시간 제한은 이번 범위에 포함하지 않는다.

## Oculus XR 구성 검증

Unity 6.3 권장 릴리스 Oculus XR Plugin 4.5.6 및 XR Plug-in Management 4.6.1을 Validation 프로젝트에 설치했다.
Android OculusLoader 한 개, Initialize XR on Startup, Multiview, Quest 2/Pro/3/3S를 구성했다.
이 경로는 Unity Oculus XR Plugin 검증이며 Meta XR All-in-One SDK와 OVRInput 전용 어댑터의 검증은 포함하지 않는다.

## OpenXR 구성 검증

Unity 6.3 권장 릴리스 OpenXR Plugin 1.16.1을 Validation 프로젝트에 설치했다.
Android OpenXRLoader 한 개, Initialize XR on Startup, Single Pass Instanced/Multi-view를 구성했다.
Meta Quest Support와 Oculus Touch/Touch Pro/Touch Plus 프로필, Quest 2/Pro/3/3S 대상을 활성화했다.
OpenXR의 공식 Project Validation 필수 오류는 0건이다.
PoseControl/StickControl/입력 지연 최적화에 대한 선택적 권고는 현재 사용하는 위치/회전/트리거 연결과 별개로 남긴다.
SSAO 권고는 템플릿 PC_Renderer에서 발생한다. Android 기본 Mobile_Renderer에는 해당 기능이 없다.

두 경로 공통으로 IL2CPP/ARM64, Vulkan, Linear, 최소 API 29, GameActivity, Landscape Left,
모바일 URP HDR 끄기/Render Scale 1/MSAA 4x를 적용했다.
구성 에셋은 Assets/XR 아래, 전환·검증 도구는 전용 샘플 Editor 아래에 저장했다.
두 provider를 함께 활성화하는 fallback에 의존하지 않으며 기본 저장 상태는 OpenXR이다.
SDK 패키지는 Oculus/OpenXR provider 의존성·초기화·설정 변경 코드를 포함하지 않는다.
개발사 프로젝트의 XR 정책을 유지하고, AuthScene 제거 때 XR을 종료하지 않는다.

최종 VR 입력 구현 후 21개 테스트가 통과했다. Oculus/OpenXR의 일반 및 Development Demo APK 4개 빌드가 모두 성공했다.

| 검증 | Oculus | OpenXR |
| --- | --- | --- |
| APK | ClassLinkAuthValidation-Oculus.apk | ClassLinkAuthValidation-OpenXR.apk |
| 일반 APK 크기 | 52,521,438바이트 | 48,384,442바이트 |
| Development Demo APK | ClassLinkAuthValidation-Oculus-Demo.apk | ClassLinkAuthValidation-OpenXR-Demo.apk |
| Demo APK 크기 | 63,374,526바이트 | 63,371,626바이트 |
| provider 네이티브 라이브러리 | libOculusXRPlugin.so | libUnityOpenXR.so |
| ABI / IL2CPP | arm64-v8a / libil2cpp.so 확인 | arm64-v8a / libil2cpp.so 확인 |
| AndroidManifest | VR 카테고리·headtracking·4개 Quest 대상 확인 | VR 카테고리·headtracking·4개 Quest 대상 확인 |

APK 내부 AndroidManifest는 aapt로 직접 검사하고 Logs/ClassLinkXRManifest-*.txt에 기록했다.
빌드 후 Android 로더가 OpenXR 한 개로 복원됐음을 저장된 GUID까지 확인했다.
설치 과정에서 생성된 미등록 Oculus 설정 중복 에셋은 참조가 없음을 확인하고 제거했다.
실기 설치·실행은 앞선 사용자 중지 요청 이후 재개하지 않았다. Quest 양안 표시/추적/입력 및 전환은 미검증이다.

## VR 입력·씬 전환 및 정리 리뷰

AuthXRPointerRig는 UI 액션을 씬마다 복제하고 실제 InputSystemUIInputModule의 hit 결과로
레이/커서를 그린다. 원본 액션 에셋과 개발사 입력 맵은 수정하지 않는다.
OpenXR aim pose가 있으면 사용하고 일반 Oculus device pose로 fallback한다.
연결 해제/추적 손실 시 hover/press를 해제하고 컨트롤러와 레이를 숨긴다.
이 구현은 특정 provider 초기화·종료·재중심 API나 XR Interaction Toolkit을 사용하지 않는다.
Unity UI 기본 포인터 정책은 마우스 입력 시 기존 추적 포인터를 제거한다. 새 씬의 정지한 컨트롤러 위치가
사라지지 않도록 SDK 소유 모듈에 AllPointersAsIs를 적용하고 pose의 최초 상태 확인을 활성화했다.
클릭의 최초 상태 확인은 꺼서 인증 트리거를 누른 채 전환해도 main 버튼이 자동 클릭되지 않도록 한다.

Validation main 씬에는 별도 XROrigin, HMD 카메라/리스너, 좌우 입력 리그와 월드 UI를 작성했다.
인증 상태, 카메라/리스너/EventSystem/PointerRig 개수, 남은 인증 컨트롤러 수 및 클릭 횟수로
인증 씬 제거와 main 자체 입력을 확인한다. 이 샘플 객체 생성은 SDK의 개발사 콘텐츠 변경과 분리된다.
XRGeneralSettings의 Initialize XR on Startup을 유지하며 별도의 Manager automaticLoading/Running은 꺼
동일 설정 객체에서 XR 수명이 중복 관리되지 않도록 했다. 이 설정 변경은 Validation에만 적용한다.

사용자가 명시적으로 요청한 예외로 Development Demo APK만 항상 성공하는 백엔드를 사용한다.
데모 코드는 UNITY_EDITOR 또는 CLASSLINK_AUTH_VALIDATION_DEMO + DEVELOPMENT_BUILD에서만 컴파일된다.
빌드 시 AuthScene 복사본에만 백엔드/000000 입력 준비/DEMO 문구를 추가하고 원본 SDK 씬에는 저장하지 않는다.
일반 APK 및 SDK 기본 백엔드는 실패 상태를 유지한다. Demo 앱 ID와 APK 이름도 일반 빌드와 구분한다.

Runtime/Data는 Scenes/Prefabs/Input/Images/Fonts/Materials로 나누고 모든 C#과 asmdef는 Scripts로 옮겼다.
기존 파일의 meta GUID를 유지해 씬/프리팹/스크립트/폰트/로고 참조를 보존했다.
중복 UI 리소스나 성공 백엔드를 SDK에 추가하지 않았다. 미사용 코드와 이전 경로 참조를 검사한다.

최종 리그 재생성 뒤 21개 전체 테스트가 통과했다(실패/건너뜀 0개).
가상 컨트롤러는 player 입력 프레임에서 연속 추적 샘플을 전달하며 실제 Input System → UGUI 이벤트를 사용한다.
버튼의 onClick을 직접 호출해서 씬 전환을 통과시키지 않는다.
Logs/VR/AuthPointer.png와 MainRig.png를 1920×1080으로 렌더링해 UI와 레이의 표시를 확인했다.
메타/어셈블리/필수 리소스/기본 백엔드 검사는 45개 패키지 에셋·폴더를 대상으로 통과했다.

두 Demo APK에서 별도 앱 ID, debuggable, VR 매니페스트, ARM64/IL2CPP, 해당 provider 라이브러리,
Demo 타입/인증 씬의 DEMO 문구 및 main 리그 리소스를 확인했다.
두 일반 APK에서는 Demo 백엔드/진입 타입/테스트 subject/DEMO 문구가 빠지고
backend_not_configured 기본 실패 코드가 유지됨을 실제 IL2CPP metadata와 씬 데이터로 확인했다.
검사 결과는 Logs/ClassLinkXRPackage-*.json 및 ClassLinkXRManifest-*.txt에 기록했다.

SDK 원본 AuthScene은 빌드 후에도 backend 참조가 비어 있다. 프로젝트의 기본 Android 로더는
OpenXR 한 개로 복원됐고 Initialize XR on Startup은 켜져 있다.
작업과 관계없는 UWP 이름/버전 자동 보정은 커밋에서 제외한다.
남은 작업은 실제 서버 어댑터 연결과 Quest 실기에서의 양안/HMD/좌우 조작/추적 복귀/씬 전환 확인이다.
