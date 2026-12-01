# ClassLink Auth 검증 프로젝트

Unity 6000.3.23f1. `Packages/manifest.json`에서 SDK 로컬 패키지와 `testables`를 연결했습니다.
기존 `Assets/_Project/Scenes/main.unity`를 개발사 시작 씬으로 사용하며 기존 씬 콘텐츠는 수정하지 않습니다.

2026-12-01 검증 결과: Unity 전체 컴파일, SDK/통합 테스트 **10개 통과**, 실제 잘못된 씬 목록 빌드 차단,
Android **ARM64/IL2CPP APK 빌드 성공**. APK는 약 32.4 MiB이며 서버 미연결 상태이므로 인증은 실패합니다.
Quest 기기 실행은 미검증입니다.

- **ClassLink > Validation > Run SDK Tests**: main 씬으로 SDK 설정을 적용하고 패키지 6개 + 샘플 통합 4개 테스트 실행.
  실제 Enter/Exit PlayMode로 실패 시 AuthScene 유지, 성공 시 main 전환 및 관리자만 유지됨을 검사합니다.
  전역/비활성 override Profile 씬 목록 자동 복원과 Editor 백엔드 플레이어 빌드 차단도 검사합니다.
  결과: `Logs/ClassLinkAuthTests.xml`.
- **ClassLink > Validation > Build Android Validation APK**: Android로 전환하고 잘못된 실제 씬 목록의 빌드를 먼저 시도한 뒤 정상 목록으로 APK 생성.
  결과: `Logs/ClassLinkInvalidBuild.txt`, `Logs/ClassLinkAndroidBuild.txt`, `Builds/ClassLinkAuthValidation.apk`.
  에러 로그의 `actual build scenes must start with AuthScene at index 0`는 첫 번째 음성 검증의 의도한 결과입니다.

검증 메뉴는 백엔드/UI 설정을 비웁니다. 테스트 전용 `ValidationBackend`는 Editor 전용 테스트 asmdef에만 존재합니다.
테스트 종료 시 임시 백엔드/Build Profile 에셋과 설정 참조를 정리합니다. SDK 플레이어 코드는 성공을 시뮬레이션하지 않습니다.
`Library`, `Logs`, `Temp`, `Builds`는 커밋 대상에서 제외합니다.

이 프로젝트는 XR 플러그인/Quest 입력/인증 UI를 구현하지 않은 검증용 프로젝트입니다.
APK 생성 성공과 Quest VR 실기 호환성 검증은 별개이며, 실제 배포 전 XR 및 서버/UI 연결이 필요합니다.
