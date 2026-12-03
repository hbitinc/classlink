# Quest APK 전달 — 2026-12-03

## SDK 1.1.1 라이브 검증용 APK

빌드 소스 커밋: `5cca237`. Unity 6000.3.23f1 / IL2CPP / ARM64 / Vulkan.
BACKEND_DEV 없이 빌드했으며 `https://api.metaclasslink.kr:8190`에 연결한다.
APK 파일명과 내부 versionName 모두 SDK 버전 1.1.1을 사용한다.
파일명은 소문자로 `classlink-auth-validation-{xr}-{live|dev}-v{sdk-version}.apk`다.

위치: `modules/auth/samples/ClassLinkUnityAuth_Validation/Builds/`.

| XR | APK | 크기 | SHA-256 |
| --- | --- | --- | --- |
| OpenXR | classlink-auth-validation-openxr-live-v1.1.1.apk | 48,681,338 bytes | f05abff35905b29b43e84f172a80a5ab1313c633f10b53117ffeb4c1985df8ad |
| Oculus XR Plugin | classlink-auth-validation-oculus-live-v1.1.1.apk | 52,818,314 bytes | 661936c4d9f21c484ddbc72aedfdec92e03ec24233f98b112bf4744f5968c69b |

두 BuildReport가 Succeeded이며 APK 서명 검증을 통과했다. versionName 1.1.1,
ARM64/IL2CPP, AuthScene(level0)/main(level1), XR별 네이티브 라이브러리,
INTERNET/VR headtracking, 일반 빌드(non-debuggable)를 확인했다.
실제 라이브 API·암호화 저장 코드와 라이브 캐시 경로가 포함되며,
개발 API·개발 캐시 경로·Demo 백엔드·Editor 테스트 주입 코드·인증 캐시 파일은 제외됐다.
앱 ID와 Android Debug 서명은 이전 APK와 같으므로 두 XR 버전은 같은 검증 앱을 교체하는 빌드다.
서버 환경별 인증 캐시가 분리되므로 개발 서버 인증정보로 라이브 인증을 대체하지 않는다.

동봉 검사 기록은 `classlink-auth-validation-live-v1.1.1-builds.json`,
`classlink-auth-validation-live-v1.1.1-sha256sums.txt`다. 빌드 후 기본 XR은 OpenXR로 복원했다.
라이브 서버가 준비되지 않아 실제 서버 요청·기기 인증·Quest 설치/실행은 하지 않았다.
빌드 과정에서 인증코드를 사용하지 않았다. 실제 라이브 인증은 서버 준비 후 별도로 확인한다.

## 이전 개발 서버용 APK (이력)

소스 커밋: `f474a2b4a8e38b503e06de24a909e0a715451fb6`.
Unity 6000.3.23f1 / IL2CPP / ARM64 / Vulkan / 최소 Android API 29 / 대상 API 36.
두 APK는 일반 빌드이며 BACKEND_DEV를 사용해 `https://dev-api.metaclasslink.kr:8190`에 연결한다.
인증 성공 시뮬레이터는 포함하지 않는다. 이 빌드·검증에서 인증코드를 추가 사용하지 않았다.

파일 위치: `modules/auth/samples/ClassLinkUnityAuth_Validation/Builds/`.

| 환경 | APK | 크기 | SHA-256 |
| --- | --- | --- | --- |
| Meta Quest / Oculus XR Plugin 4.5.6 | ClassLinkAuthValidation-Oculus.apk | 52,818,298 bytes | fd4f8bdc888430d1b35a1ff50a0ccefc4ff2466d5290be62d46961410a3f6c9b |
| Unity OpenXR Plugin 1.16.1 | ClassLinkAuthValidation-OpenXR.apk | 48,681,314 bytes | 53aff56e87d333f5dbcfdb90d3d253b97705c24e904c98b76d8ad9cee39250a4 |

Meta 버전은 Oculus XR Plugin 기반이며 Meta XR All-in-One 전용 기능을 추가한 빌드는 아니다.
두 버전의 앱 ID는 `com.UnityTechnologies.com.unity.template.urpblank`로 같고 서명도 동일하다.
따라서 함께 설치하는 별도 앱이 아니라 같은 검증 앱을 교체하는 두 빌드다.
`adb install -r <APK>` 등 앱 데이터를 유지하는 업데이트 설치로 바꾸면 기존 기기 인증 캐시를 유지할 수 있다.
앱 이름은 ClassLinkUnityAuth_Validation이다. 기존 검증 앱과 호환되도록 앱 ID를 변경하지 않았다.

### 이전 개발 APK 확인

- 두 BuildReport 모두 Succeeded. Android XR 설정 검증에서 선택한 로더 한 개만 활성화했다.
- Oculus APK에 libOculusXRPlugin.so, OpenXR APK에 libUnityOpenXR.so 포함.
- AuthScene(level0)/main(level1), 실제 API 어댑터, 개발 캐시 경로, 암호화 저장 코드 포함.
- 라이브 서버 주소, Demo 백엔드, Editor 테스트/주입 코드, 제공된 인증코드, PC 인증 캐시 제외 확인.
- INTERNET/ACCESS_NETWORK_STATE 및 VR headtracking/Quest VR 카테고리 확인.
- 두 서명 검증 통과. Android Debug 인증서로 서명된 검증용 APK이며 android:debuggable은 false.
- 빌드 후 Validation 기본 provider를 OpenXR로 복원했고 SDK 씬/프로젝트 설정에 추가 변경이 없음을 확인.

Builds/SHA256SUMS.txt와 AuthBuilds-2026-12-03.json에 전달 파일 검사 정보를 동봉했다.
상세 검사 결과는 Logs/ClassLinkXRPackage-*.json 및 ClassLinkXRManifest-*.txt에 있다.
APK/로그/검사 생성물은 Git 제외 대상이며 이 문서와 소스만 커밋한다.
에이전트는 Quest 설치·실행·기기 등록을 시도하지 않았다.
사용자가 2026-12-03 오큘러스에서 정상 동작을 확인했다고 보고했다.
확인한 APK 변형/기기 모델/세부 시나리오는 명시되지 않았으므로 두 provider의 모든 실기 동작을 검증한 것으로 확대하지 않는다.
