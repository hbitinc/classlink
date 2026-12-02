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
서버/Quest XR 런타임/실기 입력 검증은 별도입니다. 상세 결과는 ../../verification/REVIEW.md를 참고하세요.

SDK 담당자용 AuthUIAuthoring.Build는 패키지 프리팹과 SDK 씬을 다시 생성합니다.
AuthUIAuthoring.CaptureAllScreens는 Logs/AuthUI에 13개 상태의 1920×1080 렌더와 레이아웃 좌표를 기록합니다.
Editor 실행 중 Library/ClassLinkAuthValidation.request에 tests, ui, capture-ui 또는 android를 기록하면
각각 테스트, UI 재생성 후 테스트, 상태 화면 캡처, Android 검증 빌드를 실행합니다.
실행 중 테스트/빌드/컴파일과 겹치면 끝난 뒤 처리하며 요청 파일은 자동 제거됩니다.
이는 전용 검증 프로젝트의 개발 자동화이며 SDK 사용자 메뉴나 설정을 만들지 않습니다.
