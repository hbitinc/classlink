# Unity Auth SDK 요구사항 리뷰

2026-12-02 갱신 / Unity 6000.3.23f1 / 검증 프로젝트 `samples/ClassLinkUnityAuth_Validation`.
저장소와 상위 경로에 AGENTS.md는 없었으며 기존 검증 프로젝트의 main 씬 콘텐츠는 수정하지 않았다.

## 요구사항 대조

| 요구사항 | 구현 및 확인 |
| --- | --- |
| Unity 6.3 UPM, classlink.unity.auth | package.json의 unity=6000.3. Runtime 어셈블리/네임스페이스는 ClassLink.Unity.Auth, Editor/Tests도 동일 접두사. 실제 Unity 컴파일 확인. |
| AuthScene 시작, 성공 후 별도 개발사 씬 | 패키지 AuthSceneController가 Resources 설정을 읽고 성공 시 전체 경로로 Single 로드. PlayMode 통합 테스트 확인. |
| 실패 시 개발사 씬 진입 금지 | 미설정 백엔드, null/예외, 취소, 늦은 응답은 성공 전환을 하지 않음. 기본 백엔드 실패 및 PlayMode AuthScene 유지 확인. |
| 관리자만 씬 전환 후 유지 | 별도 빈 루트의 AuthStateManager만 DontDestroyOnLoad. 성공 후 컨트롤러 제거, 관리자 한 개/자식 없음 확인. |
| AuthScene 활성 0번/자동 복원 | 최초 자동 적용 시 삽입. 전역 이벤트와 Profile 폴링, 재진입 가드/동일성 검사. 전역 목록 삭제 및 비활성 별도 Profile의 이동/비활성/중복 자동 복원 확인. |
| 실제 빌드 목록/Unity 6 Profile | globalScenes와 override 목록을 구분. BuildPlayerContext.BuildPlayerOptions.scenes 검증. 잘못된 실제 BuildPipeline.BuildPlayer 호출이 SDK 예외로 차단됨을 확인. |
| 별도 개발사 씬 설정/기존 콘텐츠 유지 | Assets의 설정에 씬 GUID/경로 저장. 다른 씬 목록 항목의 순서/활성 상태 보존 테스트. 개발사 콘텐츠 객체 변경 로직 없음. UI 탐색은 SDK AuthScene 내부로 제한. |
| Runtime/Editor 분리와 meta | 별도 asmdef, Unity 컴파일, 패키지 구조/GUID 검사. 파일 이름 변경 시 기존 meta GUID 유지. |
| 필수 에셋 빌드 포함 | AuthScene을 명시적 씬 배열에 포함. Assets/Resources 설정과 직렬화된 백엔드 참조와 AuthScene 내부 UI 참조 사용. 실제 Android IL2CPP APK 생성 확인. |
| 백엔드/UI 연결부만 제공 | IAuthBackend/IAuthUI/AuthBackendProvider와 실패 기본 구현. 서버 주소/방식/입력 미결정. 테스트 성공 백엔드는 Editor 테스트 어셈블리 전용이며 빌드 설정 연결 시 차단. |
| 설정 UI/사용자 메뉴 미노출 (12/02 변경 요청) | SettingsProvider와 모든 ClassLink MenuItem 제거. 기존 활성 시작 씬을 최초 자동 기록하고 AuthScene을 삽입. Inspector 설정 필드 숨김. Unity 기본 빌드를 사용하며 초기화/씬 누락 시 기존 빌드 검증으로 차단. |
| 설치/확장/제한 문서 | SDK와 샘플 README에 설치, 설정, 인덱스 변경 경고, 빌드, UI/백엔드 확장, 인증 전 전역 초기화 가능성 기록. |

## 발견 후 수정한 문제

12/02: Unity 비숙련 사용자에게 옵션을 노출하지 않도록 설정 화면·Auth/Validation 메뉴와 전용 APK 메뉴 코드를 제거했다.
백엔드는 SDK 통합 코드로 연결하며 UI는 AuthScene 안에 배치한다. 최초 초기화는 활성 목록의 기존 시작 씬을 기록하며, 시작 씬이 없을 때는 대기한다.
자동 초기화 테스트는 설정 에셋 삭제/복원 사이에 자동 재생성이 끼어들지 않도록 에셋 교체를 배치 처리한다.


1. 어셈블리 이름에서 Unity가 빠져 있었다. asmdef 파일/이름/참조, 네임스페이스, InternalsVisibleTo, 테스트 필터, 직렬화 설정과 문서를 ClassLink.Unity.Auth 계열로 통일했다.
2. 컨트롤러의 별도 제출 잠금 때문에 취소를 무시하는 백엔드가 완료되기 전에는 UI 재시도가 차단됐다. 중복 요청 제어를 상태 관리자로 일원화했다. 실제 UI 이벤트로 미완료 요청 취소 → 즉시 재시도 → 성공 씬 전환 → 이전 성공 응답 무효화를 검사하는 회귀 테스트를 추가했다.

3. 별도 UI 프리팹 참조/생성 경로를 제거하고 AuthScene 내부의 IAuthUI를 연결한다. 중복 UI는 실패 처리하고 다른 씬의 UI는 연결하지 않는다.
4. 수동 설정 시절의 초기화 완료 플래그를 제거했다. 저장된 시작 씬 GUID/경로로 상태를 판단하며, GUID가 기록된 씬이 삭제돼도 다른 시작 씬을 자동 선택하지 않도록 유지했다.

## 검증과 정리

- Unity Test Runner: 패키지 7개 + 샘플 통합 7개 = **14개 통과**, 실패/스킵 0.
- 12/01: 실제 잘못된 빌드 씬 배열 차단 및 정상 Android ARM64/IL2CPP APK 생성. 12/02 UI 제거 변경 후 APK 재빌드는 미실행.
- 12/02: 실제 Unity 메뉴/Project Settings 화면에서 SDK 항목 제거 확인. 초기화 대기/재개/멱등성 및 UI 미등록 회귀 검사 추가. 씬 내부 UI 연결/중복 차단/취소 재시도/제거와 기록된 씬 누락 처리도 검증.
- Python 패키지 검사: JSON/asmdef 이름·참조, Runtime의 Editor API 배제, meta 존재/GUID 고유성, AuthScene 스크립트 참조.
- 일회성 .NET 대역 검증 도구와 임시 테스트 에셋 제거. 테스트용 UI 어댑터는 UNITY_EDITOR 제약으로 플레이어에서 제외.
- Library/Temp/Logs/Builds 및 APK는 샘플 .gitignore로 소스 커밋에서 제외. 기존 URP 설정 에셋은 프로젝트의 렌더 파이프라인 참조가 있어 유지.

## 남은 확인 범위와 제한

확인한 범위에서 미해결 필수 요구사항 위반은 발견하지 않았다. 아래 항목은 확인되지 않았거나 의도적으로 범위 밖이다.

- Quest 실기/XR 입력/VR UI 및 실제 서버 연결은 미검증. 현재 APK는 미설정 백엔드로 인증 실패하는 검증 앱이다.
- 활성 custom override Profile의 정상 Android 빌드는 미검증. 비활성 override Profile 자동 복원과 실제 전달 씬 배열 검증은 확인했다.
- Domain/Scene Reload 비활성 조합별 반복 실행, 외부 빌드 플러그인의 모든 조합은 미검증.
- 전역 초기화/개발사 코드의 임의 씬 로드는 인증보다 먼저 실행될 수 있다. 서버 권한 검사를 별도로 구현해야 한다.
- 로그아웃/세션 복원/토큰 갱신/시간 제한/자동 네트워크 재시도는 이번 범위에 포함하지 않았다.
- 읽기 전용 Profile 또는 패키지 에셋 자체 삭제는 자동 복구 범위 밖이며 복구가 필요하다.
