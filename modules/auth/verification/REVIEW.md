# Unity Auth SDK 리뷰

2026-12-02 / Unity 6000.3.23f1 / SDK 0.2.0.

2026-12-03 UI 수정안의 화면별 비교·반영·검증 및 테스트 보조 코드의 로그 문제는 [UI_REVISION.md](UI_REVISION.md)에 기록했다.
실제 서버 어댑터 연결과 최신 제한 사항은 [BACKEND_INTEGRATION.md](BACKEND_INTEGRATION.md)에 기록한다. 아래는 2026-12-02 기준 검토 이력이다.

## 확정한 정책

- AuthScene은 활성 실제 빌드 0번, 인증 후 대상은 실제 1번이다.
- 시작 씬 GUID/경로, AuthSettings, 초기화 완료 플래그, UI 프리팹 선택, 사용자용 메뉴/설정 페이지는 없다.
- 최초 인증 패널은 숨기고 로컬 정보와 온라인 상태를 확인한다.
- 저장된 인증의 온라인 GetAuthStatus 유효 결과만 UI 없이 자동 진입한다.
- SetAuth 성공은 저장 후 성공 화면/콘텐츠 시작하기를 기다리고, 오프라인 허용은 안내/콘텐츠 시작을 기다린다.
- 오프라인 종료 시점은 **인증 종료 시점 - 오프라인 인증 완료 허용일 수**다.
- 예: 인증 종료 12월 31일, 허용일 수 1일 → 오프라인 종료 12월 30일.
- 현재가 인증 종료 시점 이상이면 사용기간 만료, 오프라인 종료 시점 이상/인증 종료 전이면 인증 갱신 필요다.
- 종료 시점은 제외한다. 남은 오프라인 일수는 남은 시간의 일수를 올림하며 버튼 클릭 시 다시 검사한다.
- 로컬 항목의 인증 완료일은 별도 완료일이 아니라 인증 종료일을 뜻한다.

## 요구사항 구현 리뷰

| 항목 | 구현·확인 |
| --- | --- |
| Unity 6.3 UPM/어셈블리 | classlink.unity.auth, ClassLink.Unity.Auth 계열 Runtime/UGUI/Editor/Tests 분리 |
| 씬 정책 | 전역/Assets 별도 Build Profile의 0번·활성·중복 자동 복원, 재진입 가드 |
| 실제 빌드 검증 | 실제 BuildPlayerOptions.scenes의 0번/1번/중복/에셋 확인, 오류 목록 빌드 차단 |
| 1번 누락 안내 | Add Open Scenes/드래그/체크박스/첫 활성 콘텐츠 씬/별도 Profile 등록 절차 안내 |
| 콘텐츠 보존 | 개발사 객체 비활성화/변경 없음, 빈 상태 관리자만 DontDestroyOnLoad |
| API 계약 | GetAuthStatusAsync(AuthCode,DeviceId), SetAuthAsync(AuthCode,DeviceId), 완료/인증일/종료일/허용일 수 |
| 미설정 백엔드 | backend_not_configured 실패, 기본 성공 없음 |
| 온라인 상태 | 유효 자동 진입, 만료/정지 재입력, 기타 오류 안내 후 종료 |
| 오프라인 상태 | 확정된 종료일 계산, 기간 만료 우선, 갱신 필요/남은 일수/버튼 시점 재검사 |
| 저장 실패 보호 | 디스크 저장 완료 전 성공 아님, 실패/잘못된 응답/취소/늦은 응답은 진입 차단 |
| 로컬 파일 | GUID 키, Device ID·앱 ID·빌드 영역 salt, PBKDF2-SHA256, AES-CBC + HMAC-SHA256 |
| 파일 안정성 | MAC 검증 후 복호화, 무작위 salt/IV, 같은 경로 임시 파일 flush/교체, 크기 제한 |
| UI 변경 | 도움말 링크 제거/종료 중앙 정렬, 종료 확인은 확인, 안내는 종료하기, 만료·갱신 문구 분기 |
| SetAuth 오류 | 코드와 화면 유지, 키패드·인증 버튼 사이 검은 배경/빨간 한 줄 메시지 2초 |
| UI 우회 방지 | 화면 표시와 실제 허가 분리, Flow 허가와 상태 관리자 상태를 모두 검사 |
| Quest 입력 | 공통 HMD pose, 좌우 컨트롤러/레이/커서, OpenXR aim pose/Oculus generic pose |
| XR 수명 | SDK XR 초기화·중지·재중심 없음, 씬별 카메라·입력 제거, XRI/Meta 전용 API 의존 없음 |
| 리소스 | Scripts/Data 종류별 분리, 기존 GUID 보존, 로컬 한글 폰트/로고/머티리얼 직렬화 참조 |

온라인에서 만료·정지를 확인한 캐시를 제거한다. 제거 실패도 같은 세션에서 다시 오프라인 권한으로 사용하지 않는다.
서버의 Unavailable만 네트워크 실패로 취급하고 캐시 정책을 검사한다. 미설정/거부/서버 응답 오류는 그렇게 취급하지 않는다.
처음부터 연결이 없고 캐시도 없으면 안내 후 종료한다.
신규 성공 화면에서 오래 기다려 만료되거나 네트워크가 끊겨도 시작 버튼에서 다시 검사한다.

## 코드·리소스 정리

기존 단일 AuthenticateAsync/AuthResponse, IAuthContinueUI, UI의 전체 화면 SetAuth 오류 분기를 제거했다.
AuthFlow가 비동기 인증을 관리하고 AuthStateManager는 씬 전환 후 상태만 보관한다.
UI는 IAuthUI.Present와 입력/기본 동작/종료 이벤트로 연결한다.
오래된 코드·기간 규칙과 충돌하는 문서는 현재 계약으로 갱신했다. public API 변경에 맞춰 0.2.0으로 올렸다.
SDK 사용자에게 새 설정/옵션/선택지를 추가하지 않았다.

## Editor 검증 결과

전체 **44개 테스트 통과**, 실패/건너뜀 0개.

- 빈/비활성 1번, 구체적 등록 안내, 실제 목록 검사, 전역·별도 Profile 복원.
- 온라인 유효/만료/정지/알 수 없는 상태/서버 오류, 현재 1번 재정렬 후 로드.
- 최초 숨김, 성공 저장 완료 대기, 새 인증의 수동 시작, 기존 온라인 인증의 자동 시작.
- 오프라인 종료 계산/정확한 경계/시간대/오프라인 안내 대기 중 만료/네트워크 변화.
- 코드 유지/2초 오류 제거, 문구 분기, 종료 확인과 host Quit 호출, UI 표시만을 이용한 우회 차단.
- null/예외/저장 실패/중복/취소/취소 무시 응답/오래된 저장 응답 차단.
- 실제 암호화 파일의 모든 필드 왕복, 무작위 암호문, 파일 교체, 다른 기기·앱 거부.
- 헤더/salt/IV/암호문/MAC 변조, 초과 크기, 취소 저장 및 잘못된 레코드 거부.
- 실제 가상 XR 장치 이벤트로 숫자 → 인증 → 성공 화면 → 콘텐츠 시작 → main 버튼 클릭.
- 정지한 컨트롤러의 씬 전환 위치 유지, 추적 손실/복귀, 누른 트리거의 자동 클릭 방지.
- 전환 후 카메라/리스너/EventSystem/포인터 각 한 개, 인증 컨트롤러 제거, 상태 관리자 한 개.

Unity Test Runner 결과는 Logs/ClassLinkAuthTests.xml에 저장했다.
메타/GUID/어셈블리/씬/필수 리소스/LFS 실제 파일/기본 backend 검사 52개 에셋·폴더를 통과했다.
Logs/AuthUI에 초기 숨김, 입력 완료, 오류 한 줄, 성공, 만료/갱신 문구 변형 등 13개 화면을 직접 렌더링했다.
키패드와 인증 버튼 사이 오류 라벨 및 중앙 종료 버튼, 종료 전용 만료 화면을 이미지로 확인했다.
Logs/VR에는 실제 입력 테스트 중 인증 포인터와 main 클릭 횟수 확인 화면을 저장했다.

## Android 검증

Validation에는 XR Management 4.6.1, Oculus XR Plugin 4.5.6, OpenXR Plugin 1.16.1을 사용한다.
provider는 한 개씩 검증하고 기본 상태는 Android OpenXR/Initialize XR on Startup이다.
XRGeneralSettings가 수명을 관리하고 Manager의 별도 automaticLoading/Running은 끈다.
IL2CPP/ARM64, Vulkan, Linear, API 29+, GameActivity, Landscape Left, 모바일 URP HDR 끄기/MSAA 4x다.
Quest 2/Pro/3/3S, OpenXR Touch/Touch Pro/Touch Plus 프로필을 설정했다.
이 변경은 Validation에만 적용하며 SDK가 개발사 XR 설정을 바꾸지 않는다.

0.2.0 일반·Development Demo APK 4개 빌드가 모두 성공했다.

| 항목 | Oculus | OpenXR |
| --- | --- | --- |
| 일반 APK | ClassLinkAuthValidation-Oculus.apk | ClassLinkAuthValidation-OpenXR.apk |
| 일반 크기 | 52,783,678바이트 | 48,646,742바이트 |
| Demo APK | ClassLinkAuthValidation-Oculus-Demo.apk | ClassLinkAuthValidation-OpenXR-Demo.apk |
| Demo 크기 | 78,338,369바이트 | 78,335,469바이트 |
| ABI/백엔드 | ARM64/IL2CPP | ARM64/IL2CPP |
| provider 라이브러리 | libOculusXRPlugin.so | libUnityOpenXR.so |

APK metadata에서 AuthFlow/EncryptedAuthStore/PBKDF2/HMAC 타입이 포함됐음을 확인했다.
두 Demo는 Demo 백엔드/암호화 영역 문자열/DEMO 문구를 포함하고 별도 앱 ID·debuggable을 사용한다.
두 일반 APK는 Demo 백엔드/영역 문자열/문구와 Editor 테스트 주입 메서드를 포함하지 않으며
backend_not_configured 기본 실패 코드는 유지한다.
VR 카테고리, headtracking, Quest 대상과 네트워크 상태 확인 권한을 직접 검사했다.
Logs/ClassLinkXRPackage-*.json 및 ClassLinkXRManifest-*.txt에 검사 결과를 기록했다.
SDK 원본 씬의 backend는 빌드 후에도 비어 있고 기본 provider는 OpenXR로 복원됐다.
추가한 JSON 모듈은 검증 프로젝트에 이미 설치되어 있던 모듈이며 SDK 직접 의존성도 명시했다.

## 남은 작업·제한

- 실제 API URL/HTTP 메서드/인증 헤더/JSON/날짜 형식·시간대는 미정이다. HTTP 서버 어댑터는 아직 연결하지 않았다.
- GetAuthStatus 응답에는 기간이 없어 로컬 기간을 임의로 새로 만들지 않는다. SetAuth 성공에서만 갱신한다.
- 날짜만 응답하는 서버의 당일 종료 시각·포함 여부는 서버 규격 확정 후 어댑터에서 정해야 한다.
- Quest 실기의 양안/HMD/좌우 조작/앱 종료/파일 저장·재실행·오프라인 전환은 미검증이다.
- 콘텐츠 실행 중 주기적 인증 검사나 강제 종료는 구현하지 않는다.
- Meta XR All-in-One/OVRInput 전용 조합, 모든 외부 빌드 플러그인, Domain/Scene Reload 비활성 조합은 미검증이다.
- GUID 키는 APK에서 추출 가능하고 Device ID는 비밀 값이 아니다. 서버 서명/신뢰 시계/Keystore 보장은 추가 설계가 필요하다.
- 오프라인은 새로운 서버 정지를 알 수 없고, 로컬 시계 조작을 완전히 방지하지 못한다.
- 전역 초기화와 개발사 임의 씬 로드는 인증 전에 실행될 수 있다. 서버 콘텐츠 권한 검증은 별도로 필요하다.
- Library/Temp/Logs/Builds/APK는 Git에서 제외한다. 실제 UI PNG/OTF는 LFS, 코드/YAML/meta는 일반 Git이다.
