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

## 검증 범위

Unity Test Runner의 패키지 7개 + 샘플 9개, 총 16개 테스트가 통과했다. 다음을 확인한다.
- 기본 실패/성공, 취소 후 재시도 및 늦은 응답 무효화.
- 현재 1번으로 재정렬한 별도 씬이 실행되고 이전 main은 2번에 남는 경우의 전환.
- UI 중복 차단, 전환 후 UI/컨트롤러 제거와 관리자 한 개 유지.
- 빈/체크 해제된 목록의 1번 누락, 구체적 등록 안내, 빌드 차단 및 런타임 실패.
- 전역/별도 Profile 자동 복원, 메뉴/설정 페이지 없음.

12/01에는 실제 잘못된 빌드 목록 차단 및 Android ARM64/IL2CPP APK 생성도 확인했다.
이번 정책 변경 후 APK 재빌드 및 Quest 실기는 미실행이다.
Library/Temp/Logs/Builds는 커밋하지 않으며 임시 테스트 씬/백엔드는 정리한다.

## 제한

실제 서버/인증 UI/XR 리그/입력/Quest 기기는 아직 연결·검증하지 않았다.
활성 custom override Profile 정상 Android 빌드, Domain/Scene Reload 비활성 조합,
외부 빌드 플러그인의 모든 조합도 미검증이다.
전역 초기화와 개발사 임의 씬 로드는 인증 전에 실행될 수 있으므로 서버 권한 검증이 별도로 필요하다.
세션 복원/로그아웃/토큰 갱신/자동 네트워크 재시도/시간 제한은 이번 범위에 포함하지 않는다.
