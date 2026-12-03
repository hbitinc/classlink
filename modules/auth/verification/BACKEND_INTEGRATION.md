# 실제 인증 API 연결 — 2026-12-03

현재 소스/Validation 설정은 사용자 요청에 따라 **SDK 1.1.1 / BACKEND_DEV 제거 / 라이브 서버용**으로 변경했다.
라이브 서버 준비 전이므로 접속·인증 검증은 대기한다. 후속 요청으로 라이브 검증용 APK를 빌드하며,
전달 상태는 [APK_DELIVERY.md](APK_DELIVERY.md)에 기록한다. 아래 개발 서버 검증 결과와 기존 전달 APK는 당시 기록이다.

## 구현

- 기본 IAuthBackend를 ClassLinkAuthBackend로 연결했다. AuthScene의 provider 에셋은 필요하지 않다.
- BACKEND_DEV가 있으면 `https://dev-api.metaclasslink.kr:8190`, 없으면 `https://api.metaclasslink.kr:8190`.
- POST JSON의 class_code/device_code, GetAuthStatus/GetAppAuth 경로를 서버 계약에 맞췄다.
- HTTP 성공과 return_code=200을 모두 확인한다. GetAuthStatus의 1은 Valid, 5는 Expired이다.
  FAILED=2는 사용자 확인에 따라 일반 실패다. 인증 정지 상태/처리는 제거했다.
- SetAuth는 result_code=1과 유효한 두 날짜/누락되지 않은 0 이상의 offline_valid_day를 요구한다.
  FAILED=2, USING=3, EXPIRED=5, 알 수 없는 값은 완료로 처리하지 않는다.
- 서버 결과 문구는 기존 2초 오류 라벨에 전달한다. 수량 초과 전용 화면은 추가하지 않았다.
- [UnityWebRequest의 기본 HTTPS 인증서 검증](https://docs.unity.cn/6000.3/Documentation/ScriptReference/Networking.UnityWebRequest-certificateHandler.html)을 사용한다.
  타임아웃은 15초, redirect는 차단하며 취소/중단/Dispose는 Unity 메인 스레드에서 처리한다.
- HTTP 4xx/5xx, JSON/계약 오류, 인증서 오류는 연결 불가로 간주해 오프라인 권한을 새로 허용하지 않는다.
  실제 네트워크 연결 오류/타임아웃만 기존 오프라인 정책으로 전달한다.
- 개발 캐시는 auth-development.cache와 development 키 영역으로 분리한다.
  라이브 auth.cache/production 및 Demo 영역의 캐시를 개발 인증으로 재사용하지 않는다.
- 일반 개발사 프로젝트의 Define을 자동 변경하지 않는다. 개발 검증 때 Validation의 Android/Standalone에 BACKEND_DEV를 추가했으며,
  현재는 후속 요청에 따라 제거했다. 개발·라이브 캐시는 삭제하거나 서로 옮기지 않았다.

## 개발 서버 접속

curl과 실제 UnityWebRequest 양쪽에서 아래 두 경로에 빈 문자열 JSON을 POST했다.
HTTPS 인증서 검증을 유지했고 두 API 모두 **HTTP 400 입력 검증 응답**을 반환했다.

| 경로 | 확인 범위 |
| --- | --- |
| /teb/cert/app/GetAuthStatus | 6자리 class_code 및 필수 device_code 검증 |
| /teb/cert/app/GetAppAuth | 필수 class_code/device_code 검증 |

이후 사용자가 제공한 코드 한 개를 개발 PC의 **SystemInfo.deviceUniqueIdentifier**로 등록했다.
GetAppAuth와 GetAuthStatus는 모두 HTTP 200 / return_code=200 / result_code=1을 반환했다.
인증 등록 요청은 한 번만 보냈으며 추가 제공된 두 코드는 사용하지 않았다. 인증코드/Device ID는 문서나 Git에 기록하지 않는다.

실제 기간 응답은 다음과 같다.

```json
{"valid_start_date":"2026-12-03","valid_end_date":"2033-12-03","offline_valid_day":7}
```

응답에 시각/시간대가 없으므로 SDK 날짜 정책을 한국시간(UTC+09:00) 00:00 경계로 명시했다.
이는 서버가 제공한 시간대 정보라는 뜻이 아니다. 종료일에 하루를 더하지 않으며 기존 종료일−허용일 수 규칙을 유지한다.
위 예시는 인증 종료가 2033-12-03 00:00 KST, 오프라인 종료가 2033-11-26 00:00 KST다.
명시적 Z/오프셋의 ISO 8601 응답도 지원하며, 지원하지 않는 시간대 없는 시각 문자열은 실패한다.

처음에는 날짜 전용 문자열을 거부했으나 서버 등록 자체는 성공했다. 등록을 반복해 코드를 소모하지 않도록
수신한 성공 응답을 재사용해 파서·AuthFlow·암호화 저장·재시작 검증을 수행했다. 실제 HTTP 요청과 응답 재사용 검증을 구분한다.
개발 PC용 암호화 캐시를 저장한 뒤 실제 Editor Play도 한 번 실행해
AuthScene → 실제 상태 조회 → main 진입과 AuthScene 제거를 확인했다. SDK 객체 중에는 인증 상태 관리자만 유지됐다.
이때도 인증 등록은 하지 않고 기존 기기의 상태만 조회했다. 전체 정상 등록 요청은 1회이며 추가 제공 코드는 사용하지 않았다.

## 재현

Unity 6000.3.23f1에서 날짜 정책 및 정지 처리 제거 후 일반 테스트는 **71 passed / 0 failed / 2 skipped**다.
2개 skip은 명시적 요청이 필요한 네트워크 검증과 일회성 캡처 검증이다. 응답 재사용 통합 검증은 별도 실행해 **1 passed**다.
일반 테스트에서는 실제 PC의 저장된 권한 대신 메모리 저장소/미설정 백엔드를 Start 전에 연결한다.
등록된 캐시가 있어도 서버를 추가 조회하거나 권한을 변경하지 않는다. 수동 Editor Play는 실제 백엔드/캐시를 사용한다.
라이브 주소 선택 분기는 fake transport로 확인했고, 개발 Define 분기에서는 실제 UnityWebRequest로 접속했다.
새 테스트는 요청 필드/UTF-8/HTTP 설정, 상태 변환, 누락·잘못된 JSON/기간,
HTTP 오류의 오프라인 우회 차단, 요청 전/응답 후 취소를 검증한다.
구조 검사도 **58 package assets/folders PASS**다.
일반 결과는 Logs/ClassLinkAuthBackendTests.xml, 수신 응답 기반 검증은 Logs/ClassLinkAuthBackendCapturedFlow.json에 보관한다.
2026-12-03 일반 Oculus/OpenXR APK의 ARM64/IL2CPP 빌드 및 패키지 검증을 마쳤다.
파일·해시·서버 설정과 사용자의 오큘러스 실기 정상 동작 확인은 [APK_DELIVERY.md](APK_DELIVERY.md)에 기록했다.

Validation 프로젝트의 기존 파일 요청 브리지에 backend-dev를 요청하면 해당 프로젝트의 Define을 설정하고
AuthBackendLiveTests.DevelopmentServer를 실행한다. 일반 테스트에서는 이 네트워크 검증을 건너뛴다.
Logs/ClassLinkAuthBackendLive.json에 자격 정보/Device ID 없이 HTTP 상태와 응답 기간 필드만 기록한다.
새 등록이 필요할 때만 Library/ClassLinkAuthBackendProbeCode.txt에 승인된 6자리 테스트 코드를 한 번 넣는다.
이 파일은 소비 직후 삭제하며 Library/Logs는 Git에서 제외한다.
SetAuth는 실제 현재 Unity Device ID로 기기를 등록할 수 있으므로 공용 테스트 실행 때 코드를 자동 공급하지 않는다.
이미 등록한 응답은 Library/ClassLinkAuthBackendCapturedReplies.json으로 수동 공급해
CapturedServerRepliesPersistAndResumeWithoutRegisteringAgain을 실행한다. 이 검증은 HTTP 요청을 보내지 않는다.
일반 테스트를 마친 뒤 검증된 개발 권한을 실제 개발 PC의 SDK 암호화 캐시에 저장한다.

## 남은 확인

- 라이브 서버에는 실제 요청을 보내지 않았다.
- Quest 실기에서의 서버 연결/기기 등록/네트워크 전환 및 서버의 만료 전환 실시간 검증은 별도다.
- 서버가 날짜 경계를 다른 정책으로 확정하면 SDK의 KST 00:00 정책도 함께 변경해야 한다.
