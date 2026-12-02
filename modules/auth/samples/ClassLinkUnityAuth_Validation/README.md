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

현재 기본 앱은 미설정 백엔드로 인증에 실패합니다. UI/XR/서버 연결과 Quest 기기 검증은 별도입니다.
12/01 Android ARM64/IL2CPP APK 생성 이력은 있으며 이번 씬 정책 변경 후 APK 재빌드는 미실행입니다.
