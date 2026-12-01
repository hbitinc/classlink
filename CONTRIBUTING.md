# 저장소 작업 안내

## Git LFS와 Unity 리소스

UI 텍스처·Photoshop 원본·폰트·오디오/영상·바이너리 모델은 루트 `.gitattributes`의 확장자 규칙으로 Git LFS에서 관리합니다.
확장자 대소문자를 모두 지원합니다. SVG, 소스 코드, Unity YAML 씬/프리팹/설정, `.meta`는 일반 Git으로 관리합니다.
Unity 에셋의 `.meta`는 원본과 함께 커밋하고 GUID를 유지하세요.

개발 환경에 Git LFS를 설치한 뒤 각 체크아웃에서 한 번 실행합니다.

```powershell
git lfs install --local
git lfs pull
```

리소스는 평소처럼 `git add`, `git commit`, `git push`로 올립니다. LFS의 pre-push 훅이 바이너리를 업로드합니다.
Unity를 열기 전에 실제 파일이 다운로드되었는지 확인하세요. CI도 LFS 다운로드를 활성화해야 합니다.

```powershell
git check-attr filter -- path/to/image.png
git lfs ls-files
git lfs status
```

첫 명령의 `filter: lfs`는 규칙 적용, `git lfs ls-files`는 실제 LFS 파일 추적을 확인하는 데 사용합니다.
아직 해당 바이너리를 커밋하지 않았다면 LFS 파일 목록이 비어 있는 것이 정상입니다.
새 바이너리 형식을 추가할 때는 `.gitattributes` 규칙도 검토하여 함께 커밋하세요.
Unity의 바이너리 `.asset` 등 확장자만으로 구분하기 어려운 파일은 개별 경로를 지정합니다.

`Library`, `Temp`, `Logs`, APK 등 생성물은 검증 프로젝트의 `.gitignore`로 제외합니다.
이미 일반 Git으로 올린 대용량 파일을 LFS로 옮기는 이력 재작성은 별도 검토가 필요합니다.

참고: [GitHub Git LFS 설정](https://docs.github.com/en/repositories/working-with-files/managing-large-files/configuring-git-large-file-storage).
