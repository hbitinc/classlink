# ClassLink Unity Auth

Unity 6.3 (6000.3) UPM 패키지 `classlink.unity.auth` 버전 **1.1.3**. Runtime 어셈블리는 `ClassLink.Unity.Auth`이며
UGUI/Editor/Test 어셈블리를 분리합니다. 코드는 Scripts, 리소스는 Runtime/Data의
Scenes/Prefabs/Input/Images/Fonts/Materials에 둡니다. 기존 에셋·스크립트 GUID를 유지합니다.

## 설치와 시작 씬

Quest에서 사용하려면 먼저 프로젝트에 **OpenXR 또는 Oculus XR Plugin**을 설치·설정해야 합니다.
Edit > Project Settings > XR Plug-in Management의 Android에서 사용하는 XR 플러그인을 활성화하고
**Initialize XR on Startup**을 켭니다. Auth SDK는 XR 플러그인을 자동 설치하거나 초기화하지 않습니다.
Quest에서 손으로도 인증하려면 아래 [핸드 트래킹 설정](#핸드-트래킹-설정)을 확인하세요.

Unity의 Window > Package Management > Package Manager를 열고,
추가 메뉴에서 **Install package from git URL**을 선택해 다음 주소를 입력합니다.

```text
https://github.com/hbitinc/classlink.git?path=/modules/auth/plugins/classlink.unity.auth#main
```

Git과 Git LFS가 설치되어 있어야 하며, 저장소 접근 권한이 필요합니다.
설치 후 ClassLink Auth 패키지가 표시되고 컴파일이 완료되는지 확인합니다.
외부 개발자용 간단한 PowerPoint 가이드는 저장소의 `modules/auth/document`에 있습니다.

Input System 1.20.0, UGUI 2.0.0, Unity XR/JSON 직렬화/UnityWebRequest 모듈을 사용합니다.
프로젝트의 Active Input Handling이 Input System을 지원해야 합니다.

SDK가 **활성 AuthScene을 빌드 0번**으로 자동 등록하고 이동·삭제·비활성화·중복을 복원합니다.
전역 목록과 Assets 아래 Unity 6 별도 Build Profile 목록, Editor Play 시작 씬을 관리합니다.
**기존 씬 인덱스가 변경됩니다.** 인증 후 대상은 현재 실제 빌드 인덱스 1입니다.
비활성 씬은 인덱스에 포함되지 않으며 별도 시작 씬 GUID/경로를 저장하지 않습니다.
SDK 전용 메뉴, Project Settings 페이지, AuthSettings, UI 프리팹 선택 옵션은 없습니다.

1번이 없으면 Console에서 다음 절차를 안내하고 실제 잘못된 빌드를 차단합니다.

1. 앱 시작 씬을 열고 저장합니다.
2. File > Build Profiles > Scene List의 Add Open Scenes를 누르거나 씬을 끌어 넣습니다.
3. 체크박스를 켜고 AuthScene 바로 다음 첫 번째 활성 씬으로 배치합니다.
4. 별도 씬 목록을 쓰는 Build Profile에도 등록합니다.

실제 BuildPlayerOptions.scenes의 0번/1번/중복/에셋 존재를 검사하므로 커스텀 빌드 스크립트도 같은 규칙을 따라야 합니다.
개발사 콘텐츠 객체는 비활성화하거나 수정하지 않습니다. 전환은 LoadSceneMode.Single이며
빈 루트 AuthStateManager만 유지하고 인증 UI/카메라/컨트롤러/입력 복사본은 제거합니다.

## 인증 흐름

앱 시작 시 인증 Canvas와 패널은 **숨긴 상태**로 로컬 정보와 온라인 상태를 확인합니다.

| 상황 | 화면·동작 |
| --- | --- |
| 온라인, 저장된 코드/현재 Device ID 있음, GetAuthStatus 유효 | 패널을 표시하지 않고 1번 씬 자동 로드 |
| 온라인, GetAuthStatus 만료 | 사용기간 만료 → 새 인증코드 입력 |
| 온라인, GetAuthStatus 기타 오류 | 인증코드 안내 → 종료하기 → 종료 확인 |
| 온라인, 로컬 정보 없음/잘못된 코드/다른 Device ID | 콘텐츠 사용 인증 |
| 오프라인, 유효한 저장 정보 및 오프라인 종료 전 | 오프라인 사용 안내/남은 일수 → 콘텐츠 시작 버튼 |
| 오프라인, 인증 종료 시점 도달 | 사용기간 만료 → 종료하기 → 종료 확인 |
| 오프라인, 오프라인 종료 시점 도달/인증 종료 전 | 인증 갱신 필요 → 종료하기 → 종료 확인 |
| 오프라인, 저장 정보 없음/손상/기기 불일치/인증일이 현재보다 미래 | 인증코드 안내 → 종료하기 → 종료 확인 |

확정된 계산은 **오프라인 종료 시점 = 인증 종료 시점 − 오프라인 인증 완료 허용일 수**입니다.
인증일에 일수를 더하는 방식이 아닙니다. 종료일 12월 31일, 허용일 수 1일이면 오프라인 종료일은 12월 30일입니다.
인증 종료 검사를 먼저 하고, `현재 >= 종료 시점`은 만료로 처리합니다.
남은 일수는 `(오프라인 종료 시점 − 현재).TotalDays`를 올림합니다.
오프라인 안내를 띄운 뒤 시간이 지나도 콘텐츠 시작 버튼에서 다시 검사합니다.

6자리 숫자를 입력하고 인증하기를 누르면 SetAuth를 호출합니다.
성공 결과를 암호화 저장한 뒤 **인증이 완료되었습니다!**를 표시하고 콘텐츠 시작하기 버튼을 기다립니다.
저장 실패·미완성/잘못된 응답·예외는 성공으로 처리하지 않습니다.
SetAuth 실패는 입력 코드와 화면을 유지하고 입력 칸과 키패드 사이 검은 배경/빨간 한 줄 라벨로 2초간 표시합니다.
재시도 중 중복 요청을 막고 취소/씬 제거 뒤 도착한 응답은 저장이나 씬 전환에 사용하지 않습니다.

입력 화면의 인증코드 도움말 링크는 제거했고 앱 종료를 중앙에 배치합니다.
인증코드 안내의 버튼은 종료하기, 종료 확인의 버튼은 확인입니다.
만료/갱신 화면은 온라인 재입력과 오프라인 종료 전용 동작에 맞춰 문구를 바꿉니다.
확인은 Application.Quit을 호출합니다. Unity Editor에서 Application.Quit은 Play를 종료하지 않습니다.

온라인에서 만료를 확인하면 저장된 권한을 제거합니다. 파일 제거 실패도 현재 세션의 오프라인 재사용을 막습니다.
현재 API는 인증 정지 상태를 제공하지 않으므로 정지 판별은 구현하지 않습니다. FAILED=2는 일반 실패입니다.

## 서버 API 연결 (SDK 담당자)

기본 백엔드는 ClassLinkAuthBackend입니다. 별도 설정 에셋이나 연결 작업 없이 AuthScene에서 사용합니다.
Scripting Define Symbols에 **BACKEND_DEV**가 있으면 `https://dev-api.metaclasslink.kr:8190`,
없으면 `https://api.metaclasslink.kr:8190`에 접속합니다. Editor 여부나 Development Build 여부로 서버를 바꾸지 않습니다.
Define은 빌드 대상별로 적용합니다. SDK가 개발사 프로젝트의 Define을 임의로 추가하지 않습니다.

UnityWebRequest의 POST와 `Content-Type: application/json`을 사용합니다.
요청은 `{"class_code":"6자리 인증코드","device_code":"Unity Device ID"}`이며 두 API의 본문은 같습니다.

| 메서드 | 서버 주소 뒤 경로 | 응답 처리 |
| --- | --- | --- |
| GetAuthStatusAsync | `/teb/cert/app/GetAuthStatus` | return_code=200이고 data.result_code=1이면 Valid, 5이면 Expired |
| SetAuthAsync | `/teb/cert/app/GetAppAuth` | return_code=200이고 data.result_code=1, 유효한 기간/허용일 수가 있어야 완료 |

SetAuth의 FAILED=2, USING=3, EXPIRED=5는 인증 성공으로 변환하지 않습니다.
result_message를 사용자 오류 안내로 전달하며 없으면 SDK의 일반 오류 문구를 사용합니다.
문서에 없는 결과 코드·누락된 데이터·잘못된 JSON은 인증을 허용하지 않습니다.
요청 제한 시간은 15초이며 취소 시 Unity 메인 스레드에서 요청을 중단합니다.
플랫폼의 HTTPS 인증서 검증을 사용하며 인증서 검증을 끄거나 다른 주소로 redirect하지 않습니다.

다른 서버 어댑터가 필요하면 IAuthBackend 또는 AuthBackendProvider를 구현하고 SDK 담당자가 내부 연결을 교체합니다.
UnconfiguredAuthBackend는 명시적으로 선택한 빈 구현/테스트용이며 기본 운영 백엔드가 아닙니다.

```csharp
Task<AuthStatusResponse> GetAuthStatusAsync(AuthRequest request, CancellationToken cancellationToken);
Task<SetAuthResponse> SetAuthAsync(AuthRequest request, CancellationToken cancellationToken);
```

AuthRequest는 AuthCode와 DeviceId를 전달합니다. GetAuthStatus 응답은 Valid/Expired로 변환합니다.
SetAuth 성공 응답은 완료 여부와 AuthGrant의 AuthenticatedAt, ExpiresAt,
OfflineCompletionAllowanceDays(오프라인 인증 완료 허용일 수)를 제공합니다.

```csharp
AuthStatusResponse.Success(AuthStatus.Valid);
SetAuthResponse.Success(new AuthGrant(authenticatedAt, expiresAt, offlineCompletionAllowanceDays));
SetAuthResponse.Failure(new AuthError(AuthErrorKind.Rejected, "invalid_code", "인증코드를 확인해 주세요."));
```

날짜는 **오프셋이 명시된 DateTimeOffset**으로 전달하며 내부/로컬 저장은 UTC를 사용합니다.
실제 서버가 반환한 날짜 형식은 `yyyy-MM-dd`입니다. 시간대 정보가 없는 달력 날짜이므로
SDK는 한국시간(UTC+09:00) 00:00을 경계로 정규화합니다. 종료일 당일을 임의로 추가하지 않습니다.
이는 서버가 응답한 시간대가 아니라 기존 ‘종료일 − 허용일 수’ 규칙을 유지하는 SDK 날짜 정책입니다.
예를 들어 종료일 12월 31일, 허용일 수 1일이면 한국시간 12월 30일 00:00부터 오프라인 사용이 제한됩니다.
명시적 Z/오프셋이 있는 ISO 8601 날짜·시간도 지원하며, 다른 시간대 없는 시각 문자열은 거부합니다.
API에서 인증 완료일이라고 잘못 표기했던 로컬 항목은 별도 완료일이 아닌 **인증 종료일**을 뜻합니다.
GetAuthStatus는 기간을 응답하지 않으므로 로컬 기간을 임의로 갱신하지 않습니다. 기간 저장은 SetAuth 성공 때만 합니다.

Application.internetReachability는 연결 힌트이며 서버 접속 보장이 아닙니다.
온라인 힌트가 있어도 실제 연결 불가/타임아웃은 어댑터가 AuthErrorKind.Unavailable로 반환하면 로컬 정책을 검사합니다.
거부/미설정/서버 응답 오류는 Unavailable로 변환하지 않습니다. GetAuthStatus 기타 오류는 안내 후 종료입니다.
SetAuth 오류는 종류와 관계없이 입력 화면의 일시 메시지로 처리합니다.
어댑터는 요청 시간 제한과 CancellationToken을 지원하고 자격 증명/코드/Device ID/원본 예외를 로그에 남기지 마세요.
DisplayMessage에는 사용자에게 보여도 되는 한 줄 문구만 넣습니다.

## 로컬 저장

라이브는 `Application.persistentDataPath/ClassLink/auth.cache`, BACKEND_DEV는 같은 폴더의
`auth-development.cache`에 코드, Device ID, 인증일, 인증 종료일,
오프라인 인증 완료 허용일 수와 스키마 버전을 저장합니다. 프로젝트 Assets나 PlayerPrefs에 평문으로 저장하지 않습니다.
UnityAuthEnvironment의 기본 Device ID는 SystemInfo.deviceUniqueIdentifier이며 사용할 수 없으면 인증을 차단합니다.
임의의 기기 번호를 만들어 서버에 보내지 않습니다.

[Unity 문서](https://docs.unity.cn/6000.2/Documentation/ScriptReference/SystemInfo-deviceUniqueIdentifier.html)에 따라
Android 값은 ANDROID_ID 기반이며 서명 키/사용자·기기 환경에 영향을 받습니다. 하드웨어 시리얼 번호로 간주하지 마세요.
실제 서비스가 별도 Device ID 규격을 요구하면 IAuthEnvironment 어댑터로 연결합니다. Device ID는 세션 동안 안정적으로 유지해야 합니다.

- 코드 내 GUID 키 + Device ID/앱 ID/개발·라이브·Demo 구분/무작위 salt로 PBKDF2-SHA256 키를 유도합니다.
- 무작위 IV의 AES-256-CBC로 암호화하고 별도 HMAC-SHA256 키로 헤더·암호문 전체를 검증합니다.
- MAC 확인 뒤에만 복호화합니다. [Microsoft 권고](https://learn.microsoft.com/en-us/dotnet/standard/security/vulnerabilities-cbc-mode)를 따릅니다.
- 같은 디렉터리의 임시 파일을 flush한 뒤 교체합니다. 취소/손상/다른 기기·앱은 기존 권한으로 인정하지 않습니다.
- Demo와 일반 APK는 앱 ID와 암호화 빌드 영역이 모두 다릅니다. Demo 저장 정보를 일반 앱에서 재사용하지 않습니다.

키 변경/서명 변경/기기 ID 변경/앱 데이터 삭제 때 이전 캐시를 사용할 수 없습니다.
GUID 키는 APK 역분석으로 추출 가능하고 Device ID도 비밀 값이 아닙니다.
이 저장 구조는 평문 노출·우발적 변조를 줄이며 서버 서명·신뢰 시계·Android Keystore 기반의 위조 방지 권한 증명을 대신하지 않습니다.
로컬 시계 조작을 완전히 막지 못하므로 강한 오프라인 라이선스 보호는 별도 서버/기기 설계가 필요합니다.

## UI와 Quest XR

IAuthUI는 Submitted(코드), PrimaryRequested, ExitRequested 이벤트와 Present(AuthPresentation)를 구현합니다.
Controller는 UI의 화면 표시가 아니라 AuthFlow의 실제 허가와 동작을 확인합니다.
성공/오프라인 화면만 임의로 표시해도 사용자 씬으로 넘어가지 않습니다.
AuthStateManager.State/Presentation/Changed로 상태를 읽습니다.

World Space UGUI(1920×1080, 0.0025 배율)를 최초 HMD 수평 시선 3m 앞에 한 번 배치합니다.
컨트롤러는 검지 트리거로, 손은 레이로 가리킨 뒤 엄지와 검지를 맞대고 떼어 클릭합니다.
녹색 레이는 선택 가능, 노란색은 누르는 중입니다. 손은 레이와 커서만 표시합니다.
좌우를 독립적으로 선택하며 같은 쪽에 둘 다 연결되면 컨트롤러를 우선합니다.
Oculus에서 손만 연결된 경우에는 컨트롤러의 마지막 자세가 남아 있어도 손을 사용합니다.
컨트롤러는 조준 자세가 없으면 기기 자세를 사용합니다. 손은 유효한 조준 입력이 필요합니다.
추적 손실 시 진행 중인 클릭을 취소합니다. 장치 전환, 추적 복귀 또는 Auth 포인터가 있는 씬에
진입할 때 이미 누른 트리거나 핀치는 놓고 새로 눌러야 합니다.
각 씬의 입력 액션을 복제하고 실제 UI hit를 시각화합니다. 마우스 입력이 정지한 XR 포인터를 지우지 않게 합니다.

Auth는 XR Interaction Toolkit이나 Meta XR SDK 설치를 요구하지 않으며 XR을 초기화·중지·재중심하지 않습니다.
개발사 프로젝트의 Oculus/OpenXR 선택과 자동 XR 시작을 유지합니다.
카메라/포인터/UI는 인증 씬과 함께 제거되고 개발사 씬의 리그가 기존 XR 런타임을 사용합니다.
개발사 씬의 조작 방식과 입력 전환 정책은 해당 씬에서 관리합니다.
[리소스 출처·폰트 라이선스](Runtime/Data/RESOURCES.md)를 포함합니다.
오른쪽 Figma ‘UI 수정’ 기준으로 클래스링크 문의 문구·연락처와 중앙 종료 버튼의 전원 표시를 적용합니다.
Disable 예시인 ‘수량 초과’ 화면은 포함하지 않습니다. 문의창은 ‘종료하기’, 종료 확인창은 ‘확인’으로 동작합니다.

### 핸드 트래킹 설정

1. Quest 기기에서 손 추적을 켭니다. Android XR Plug-in Management에서 프로젝트의 기존 로더를 유지합니다.
   OpenXR을 사용하면 **Meta Quest Support**와 **Hand Interaction Profile**을 활성화하고 Touch 프로필도 유지합니다.
   Oculus XR Plugin을 사용하면 별도의 OpenXR 로더나 Meta XR SDK를 설치할 필요가 없습니다.
2. 최종 Android Manifest에 `com.oculus.permission.HAND_TRACKING` 권한과
   `oculus.software.handtracking` 기능 선언이 있는지 확인합니다. 컨트롤러도 허용하려면 기능의
   `android:required`를 `false`로 둡니다. SDK는 프로젝트 설정이나 Manifest를 변경하지 않습니다.
3. 앱 시작 시 XR이 초기화되어야 합니다. 개발사 씬에 들어간 뒤에만 생성되는 손 리그는 인증 단계에서 사용할 수 없습니다.

[OpenXR Hand Interaction Profile](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.16/manual/features/handinteractionprofile.html)의
조준 자세와 `pinchValue`를 사용하며, 핀치 값이 없는 장치는 `pointerActivateValue`를 사용할 수 있습니다.
이 경로에는 XR Hands, XRI, Meta SDK가 필요하지 않습니다. 손 관절 렌더링이나 직접 터치는 제공하지 않습니다.

`com.unity.xr.oculus` 4.x 설치 시 선택 어셈블리 `ClassLink.Unity.Auth.Oculus`가 포함됩니다.
Android에서 Oculus 입력 서브시스템을 사용하는 경우에만 플러그인에 포함된 OVRPlugin의
`ovrp_GetHandState`를 통해 조준 자세와 검지 핀치를 읽습니다. 시스템 제스처나 유효하지 않은 자세는 클릭을 취소합니다.
해당 함수나 라이브러리가 없으면 기존 컨트롤러 입력을 유지합니다. 검증 빌드는 Oculus XR Plugin 4.5.6 기준입니다.
Auth 포인터가 비활성화되면 어댑터가 만든 손 입력 장치도 제거합니다.
[Quest 손 추적 선언 안내](https://developers.meta.com/vr/documentation/native/android/mobile-hand-tracking/)

## 검증과 업그레이드

검증 프로젝트는 modules/auth/samples/ClassLinkUnityAuth_Validation입니다.
manifest에 testables: ["classlink.unity.auth"]를 설정하고 EditMode 테스트를 실행합니다.
구조 검사는 `python modules/auth/verification/verify_package.py`로 실행합니다.
버전별 APK와 실기 확인 범위는 저장소의 `modules/auth/verification/APK_DELIVERY.md`에 기록합니다.
Editor 전용 AuthUIAuthoring.Build는 패키지 씬/프리팹을 다시 생성하므로 SDK 담당자만 사용합니다.
일반 설치 때 패키지에 쓰거나 생성기를 실행하지 않습니다.

0.2의 API 변경: AuthenticateAsync/AuthResponse 대신 GetAuthStatusAsync/SetAuthAsync를 구현합니다.
IAuthUI는 Present와 PrimaryRequested/ExitRequested를 사용하며 별도 IAuthContinueUI는 제거했습니다.
성공 즉시 자동 전환하던 기존 동작은 신규 인증에 적용하지 않습니다.
AuthSettings나 초기화 완료 플래그는 다시 도입하지 않았습니다. 런타임 인증 캐시는 설정 에셋이 아닙니다.

Validation Development Demo는 서버 대역을 사용하며 일반 SDK/일반 APK는 실제 ClassLink 서버의 성공 응답이 있어야 인증됩니다.
Demo 예시 기간은 30일, 오프라인 인증 완료 허용일 수는 7일이므로 인증 직후 오프라인 잔여 기간은 약 23일입니다.
새 Demo 설치에서 인터넷 연결도 캐시도 없으면 실제 정책대로 안내 후 종료합니다.
일반 APK는 Demo 코드/주입 UI/저장 영역을 사용하지 않습니다.

인증은 앱 진입과 시작 버튼 시점에 검사합니다. 콘텐츠 실행 중 주기 검사나 강제 종료는 구현하지 않습니다.
Quest 실기의 양안/추적/조작, 모든 외부 XR 플러그인 조합은 별도 검증이 필요합니다.
정적 생성자/RuntimeInitializeOnLoadMethod/preloaded asset 등의 **전역 초기화는 인증 전에 실행될 수 있습니다.**
개발사 코드의 임의 씬 로드까지 가로채지 않으며 서버의 콘텐츠 권한 검증을 별도로 구현해야 합니다.
