# Auth UI 리소스

디자인: [ClassLink Figma 인증 화면](https://www.figma.com/design/SHsmXfGcJNQDRvogj5Trkw/?node-id=4732-5388).
4732:5397부터 4732:5732까지의 인증 화면 12종을 참조합니다. 설명/주석/관리자 웹 화면은 제외합니다.
사용자 확인에 따라 입력 칸과 문구는 6자리로 통일합니다.

- Images/ClassLinkMark.png: Figma의 72×72 ClassLink 실드 로고를 내보낸 실제 UI 이미지입니다.
  편집용 SVG 원본은 저장소 modules/auth/verification/design/ClassLinkMark.svg에 보관합니다.
- Fonts/NotoSansKR-Regular.otf, NotoSansKR-Bold.otf: Noto Sans KR 한글 서브셋의 Regular/Bold 원본입니다.
  [Noto CJK 공식 저장소](https://github.com/notofonts/noto-cjk/tree/main/Sans/SubsetOTF/KR)에서 가져왔습니다.
  SIL Open Font License 1.1에 따라 배포하며 전문은 Fonts/OFL.txt에 포함합니다.
- 패널/버튼/입력 칸: AuthRoundedGraphic이 생성하는 기본 UGUI 메시입니다.
  별도 배경 이미지나 화면 스크린샷을 런타임에 사용하지 않습니다.
- Input/AuthUI.inputactions: Unity Input System DefaultInputActions의 UI 맵을 사용합니다. HMD 액션은 카메라가 소유합니다.
  Unity 패키지 라이선스는 의존 패키지 com.unity.inputsystem을 참고하세요.
- Materials/XRPointer.mat: 컨트롤러 프록시/레이/커서의 직렬화된 공통 머티리얼입니다.
  Unity 기본 UI 셰이더를 참조하며 런타임 Shader.Find에 의존하지 않습니다.

씬은 Scenes, 프리팹은 Prefabs에 저장합니다. 코드와 asmdef는 이 Data 폴더 밖 Runtime/Scripts에 둡니다.

PNG/OTF는 Git LFS로 관리합니다. 저장소를 직접 가져올 때 git lfs install 및 git lfs pull로 실제 파일을 받으세요.
SDK를 압축/배포하는 담당자는 LFS 포인터 대신 실제 바이너리가 패키지에 포함됐는지 확인해야 합니다.
